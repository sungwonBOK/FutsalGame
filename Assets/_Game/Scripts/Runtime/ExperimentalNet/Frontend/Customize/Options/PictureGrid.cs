using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static PregameControls;

/// <summary>그림과 이름이 있는 고르기 칸을 늘어놓고, 칸이 넘치면 휠이나 끌기로 넘겨 본다.</summary>
internal sealed class PictureGrid
{
    private const float Gap = 8, CaptionHeight = 22, BarWidth = 8;

    private readonly PregameControls ui;
    private readonly RectTransform content;
    private readonly ScrollRect scroll;
    private readonly float viewHeight, cellWidth, cellHeight;
    private readonly int columns;
    private readonly List<(int index, Image border, RectTransform cell)> cells = new List<(int, Image, RectTransform)>();
    private readonly List<(float top, Action fill)> unfilled = new List<(float, Action)>();
    private readonly Scrollbar bar;

    public PictureGrid(PregameControls ui, Transform parent, float x, float y, float width, float height, int columns, float pictureHeight)
    {
        this.ui = ui;
        this.columns = columns;
        viewHeight = height;
        cellWidth = (width - BarWidth - 4 - Gap * columns) / columns;
        cellHeight = pictureHeight + CaptionHeight;

        RectTransform view = Rect(parent, "Options", x, y, width, height);
        Image hit = Solid(view, Color.clear);
        hit.raycastTarget = true;
        view.gameObject.AddComponent<RectMask2D>();
        content = Rect(view, "Content", 0, 0, width - BarWidth - 4, height);
        scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = view;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40;

        RectTransform track = Rect(view, "Scrollbar", width - BarWidth, 0, BarWidth, height);
        Solid(track, Surface).raycastTarget = true;
        RectTransform handle = Rect(track, "Handle", 0, 0, 0, 0);
        PregameControls.Fill(handle);
        bar = track.gameObject.AddComponent<Scrollbar>();
        bar.handleRect = handle;
        bar.targetGraphic = Solid(handle, Muted);
        bar.direction = Scrollbar.Direction.BottomToTop;
        scroll.verticalScrollbar = bar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        scroll.onValueChanged.AddListener(_ => FillVisible());
    }

    /// <param name="items">보여줄 선택지의 번호.</param>
    /// <param name="fill">칸의 그림을 채운다.</param>
    public void Fill(IReadOnlyList<int> items, Func<int, string> nameOf, Action<int, RawImage> fill, int selected, Action<int> pick)
    {
        foreach ((_, _, RectTransform old) in cells)
        {
            old.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(old.gameObject);
        }
        cells.Clear();
        unfilled.Clear();

        for (int i = 0; i < items.Count; i++)
        {
            int index = items[i];
            float x = i % columns * (cellWidth + Gap), y = i / columns * (cellHeight + Gap);
            RectTransform cell = Rect(content, nameOf(index), x, y, cellWidth, cellHeight);
            Image border = Solid(cell, Color.white);
            border.raycastTarget = true;
            var picture = Rect(cell, "Picture", 3, 3, cellWidth - 6, cellHeight - CaptionHeight - 3).gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            Crop(picture, cellWidth - 6, cellHeight - CaptionHeight - 3);
            Solid(Rect(cell, "Caption back", 3, cellHeight - CaptionHeight, cellWidth - 6, CaptionHeight - 3), Panel);
            Text caption = ui.Label(cell, "Caption", nameOf(index), 2, cellHeight - CaptionHeight, cellWidth - 4, CaptionHeight - 3, 14,
                true, TextAnchor.MiddleCenter);
            caption.resizeTextForBestFit = true;
            caption.resizeTextMinSize = 9;
            caption.resizeTextMaxSize = 14;
            unfilled.Add((y, () => fill(index, picture)));

            var button = cell.gameObject.AddComponent<Button>();
            button.targetGraphic = border;
            ColorBlock states = button.colors;
            states.highlightedColor = states.selectedColor = new Color(1.4f, 1.4f, 1.4f, 1f);
            button.colors = states;
            button.onClick.AddListener(() =>
            {
                Mark(index);
                pick(index);
            });
            cells.Add((index, border, cell));
        }

        int rows = (items.Count + columns - 1) / columns;
        content.sizeDelta = new Vector2(content.sizeDelta.x, Mathf.Max(viewHeight, rows * (cellHeight + Gap) - Gap));
        Mark(selected);
        ScrollTo(selected);
    }

    private void Mark(int selected)
    {
        foreach ((int index, Image border, _) in cells)
            border.color = index == selected ? Orange : Border;
    }

    /// <summary>지금 고른 칸이 처음부터 보이게 한다.</summary>
    private void ScrollTo(int selected)
    {
        int place = cells.FindIndex(cell => cell.index == selected);
        float hidden = content.sizeDelta.y - viewHeight;
        float top = Mathf.Max(0, place) / columns * (cellHeight + Gap) - (viewHeight - cellHeight) * .5f;
        content.anchoredPosition = new Vector2(0f, Mathf.Clamp(top, 0f, Mathf.Max(0f, hidden)));
        // 막대의 처음 값이 0(맨 아래)이라, 맞춰 두지 않으면 첫 배치 때 목록이 끝으로 밀린다.
        bar.SetValueWithoutNotify(hidden > 0f ? 1f - content.anchoredPosition.y / hidden : 1f);
        scroll.velocity = Vector2.zero;
        FillVisible();
    }

    /// <summary>보이는 칸의 그림만 찍게 한다. 나머지는 넘겨 볼 때 채운다.</summary>
    private void FillVisible()
    {
        float top = content.anchoredPosition.y;
        for (int i = 0; i < unfilled.Count; i++)
        {
            (float place, Action fill) = unfilled[i];
            if (place + cellHeight < top || place > top + viewHeight)
                continue;
            unfilled.RemoveAt(i--);
            fill();
        }
    }

    /// <summary>그림의 가로세로 비율이 칸과 달라도 찌그러지지 않게 가운데를 잘라 보여준다.</summary>
    private static void Crop(RawImage image, float width, float height)
    {
        const float pictureRatio = 160f / 190f;
        float ratio = width / height;
        image.uvRect = ratio > pictureRatio
            ? new Rect(0f, (1f - pictureRatio / ratio) * .5f, 1f, pictureRatio / ratio)
            : new Rect((1f - ratio / pictureRatio) * .5f, 0f, ratio / pictureRatio, 1f);
    }
}
