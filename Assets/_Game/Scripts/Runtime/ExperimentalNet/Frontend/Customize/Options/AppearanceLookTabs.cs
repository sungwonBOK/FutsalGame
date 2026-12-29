using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static PregameControls;

/// <summary>그림이나 색을 보고 고르는 탭(예시, 머리, 수염·눈썹, 색)을 그린다. 값은 편집 세션에만 쓴다.</summary>
internal sealed class AppearanceLookTabs
{
    private const int AllHair = -1;

    private static readonly (AppearanceSlider slider, string label)[] HairSliders =
    {
        (AppearanceSlider.HairLength, "길이"), (AppearanceSlider.HairVolume, "볼륨"),
        (AppearanceSlider.HairCurl, "곱슬"), (AppearanceSlider.Hairline, "이마 넓이")
    };

    private static readonly (AppearanceSlider slider, string label)[] SkinSliders =
    {
        (AppearanceSlider.SkinLightness, "밝기"), (AppearanceSlider.SkinWarmth, "노란 기"),
        (AppearanceSlider.Blush, "붉은 기"), (AppearanceSlider.SkinShine, "윤기"),
        (AppearanceSlider.Wrinkles, "주름"), (AppearanceSlider.Freckles, "주근깨"),
        (AppearanceSlider.EyeShade, "눈가 음영"), (AppearanceSlider.LipColor, "입술색")
    };

    private readonly PregameControls ui;
    private readonly AppearanceEditSession session;
    private readonly AppearanceThumbnails thumbnails;
    private readonly Action changed;
    // 탭을 오가도 보던 분류가 남아 있게 한다.
    private int hairCategory = AllHair;

    public AppearanceLookTabs(PregameControls ui, AppearanceEditSession session, AppearanceThumbnails thumbnails, Action changed)
    {
        this.ui = ui;
        this.session = session;
        this.thumbnails = thumbnails;
        this.changed = changed;
    }

    public void BuildHair(RectTransform root)
    {
        var grid = new PictureGrid(ui, root, 20, 58, 780, 306, 7, 118);
        var chips = new List<Text>();
        string[] names = HairStyles.CategoryNames.Prepend("전체").ToArray();
        for (int i = 0; i < names.Length; i++)
        {
            int category = i - 1;
            Button chip = ui.Button(root, names[i], 20 + i * 97, 10, 91, 38, () => ShowCategory(category), size: 16);
            chips.Add(chip.GetComponentInChildren<Text>());
        }
        ShowCategory(hairCategory);
        BuildSwatches(root, "머리 색", AppearanceChoice.HairColor, AppearanceOptions.HairColors, 372, () => ShowCategory(hairCategory));
        BuildSliders(root, HairSliders, 452);

        void ShowCategory(int category)
        {
            hairCategory = category;
            for (int i = 0; i < chips.Count; i++)
                chips[i].color = i == category + 1 ? Orange : TextColor;
            thumbnails.CancelPending();
            int[] styles = Enumerable.Range(0, HairStyles.All.Length)
                .Where(style => category == AllHair || (int)HairStyles.All[style].Category == category).ToArray();
            FillStyles(grid, styles, HairStyles.Names, AppearanceChoice.HairStyle, AppearanceThumbnails.Shot.Hair);
        }
    }

    public void BuildBeard(RectTransform root)
    {
        PictureGrid beards = Grid("수염", 4, 234, 90), brows = Grid("눈썹", 370, 100, 74);
        FillBoth();
        BuildSwatches(root, "수염 색", AppearanceChoice.BeardColor, AppearanceOptions.HairColors, 276, FillBoth);
        BuildSliders(root, new[] { (AppearanceSlider.BeardLength, "수염 길이"), (AppearanceSlider.BrowStrength, "눈썹 진하기") }, 508);

        PictureGrid Grid(string title, float y, float height, float picture)
        {
            ui.Label(root, title, title, 20, y, 300, 28, 18, true).color = Muted;
            return new PictureGrid(ui, root, 20, y + 30, 780, height, 8, picture);
        }

        void FillBoth()
        {
            thumbnails.CancelPending();
            FillStyles(beards, Enumerable.Range(0, BeardStyles.All.Length).ToArray(), BeardStyles.Names,
                AppearanceChoice.BeardStyle, AppearanceThumbnails.Shot.Beard);
            FillStyles(brows, Enumerable.Range(0, AppearanceOptions.BrowStyles.Length).ToArray(), AppearanceOptions.BrowStyles,
                AppearanceChoice.BrowStyle, AppearanceThumbnails.Shot.Brows);
        }
    }

    public void BuildColors(RectTransform root)
    {
        BuildSwatches(root, "피부", AppearanceChoice.SkinTone, AppearanceOptions.SkinTones, 10);
        BuildSwatches(root, "눈동자", AppearanceChoice.EyeColor, AppearanceOptions.EyeColors, 98);
        BuildSwatches(root, "축구화", AppearanceChoice.BootColor, AppearanceOptions.BootColors, 186);
        ui.Label(root, "Skin details", "피부 표현", 20, 276, 300, 30, 18, true).color = Muted;
        BuildSliders(root, SkinSliders, 316);
    }

    /// <param name="pick">시작 얼굴을 골랐을 때.</param>
    public void BuildFaces(RectTransform root, Action<int> pick)
    {
        ui.Label(root, "Face title", "얼굴 예시", 20, 6, 500, 36, 22, true);
        var grid = new PictureGrid(ui, root, 20, 46, 780, 248, 8, 96);
        grid.Fill(Enumerable.Range(0, AppearancePresets.StarterCount).ToArray(), index => "얼굴 " + (index + 1),
            (index, image) => thumbnails.Show("starter " + index, image, AppearancePresets.CreateStarter(index), AppearanceThumbnails.Shot.Face),
            -1, pick);
    }

    /// <summary>스타일마다 지금 피부색과 머리색을 입힌 그림으로 보여준다.</summary>
    private void FillStyles(PictureGrid grid, int[] styles, string[] names, AppearanceChoice choice, AppearanceThumbnails.Shot shot)
    {
        CharacterAppearance current = session.Current;
        string look = choice + " " + current.GetChoice(AppearanceChoice.SkinTone) + " " + current.GetChoice(AppearanceChoice.HairColor) +
            " " + current.GetChoice(AppearanceChoice.BeardColor) + " ";
        grid.Fill(styles, style => names[style], (style, image) =>
        {
            CharacterAppearance example = AppearancePresets.CreateDefault();
            foreach (AppearanceChoice kept in new[] { AppearanceChoice.SkinTone, AppearanceChoice.HairColor, AppearanceChoice.BeardColor })
                example.SetChoice(kept, current.GetChoice(kept));
            example.SetChoice(choice, style);
            thumbnails.Show(look + style, image, example, shot);
        }, current.GetChoice(choice), style => Choose(choice, style));
    }

    private void BuildSwatches(RectTransform root, string title, AppearanceChoice choice, Color[] colors, float y, Action chosen = null)
    {
        const float width = 776;
        ui.Label(root, title, title, 20, y, 400, 28, 18, true).color = Muted;
        float step = Mathf.Min(54f, width / colors.Length), size = step - 4;
        var rings = new List<Image>();
        for (int i = 0; i < colors.Length; i++)
        {
            int index = i;
            RectTransform ring = Rect(root, title + " " + (i + 1), 20 + i * step, y + 30, size, 38);
            rings.Add(Solid(ring, Border));
            Image face = Solid(Rect(ring, "Color", 3, 3, size - 6, 32), colors[i]);
            face.raycastTarget = true;
            var button = ring.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.onClick.AddListener(() =>
            {
                Choose(choice, index);
                Mark(index);
                chosen?.Invoke();
            });
        }
        Mark(session.Current.GetChoice(choice));

        void Mark(int selected)
        {
            for (int i = 0; i < rings.Count; i++)
                rings[i].color = i == selected ? Orange : Border;
        }
    }

    private void BuildSliders(RectTransform root, (AppearanceSlider slider, string label)[] items, float top) =>
        AppearanceSliderControl.CreateGrid(ui, root, items, top, 54, 2, session, changed);

    private void Choose(AppearanceChoice choice, int index)
    {
        session.Edit(null, appearance => appearance.SetChoice(choice, index));
        changed();
    }
}
