using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static PregameControls;

/// <summary>가운데(-1~1)나 왼쪽 끝(0~1)이 원래 모습인 슬라이더를 만든다.</summary>
internal static class AppearanceSliderControl
{
    private static readonly System.Collections.Generic.HashSet<AppearanceSlider> OneWay = new System.Collections.Generic.HashSet<AppearanceSlider>
    {
        AppearanceSlider.Wrinkles, AppearanceSlider.Freckles, AppearanceSlider.LipColor, AppearanceSlider.EyeShade, AppearanceSlider.Hairline
    };

    /// <summary>이름, 슬라이더, 원래대로 버튼을 여러 줄로 늘어놓고 편집 세션에 잇는다.</summary>
    public static void CreateGrid(PregameControls ui, Transform parent, (AppearanceSlider slider, string label)[] items, float top,
        float row, int columns, AppearanceEditSession session, System.Action changed)
    {
        const float left = 20, width = 780, reset = 40;
        float cell = width / columns, caption = columns > 1 ? 110 : 200;
        for (int i = 0; i < items.Length; i++)
        {
            AppearanceSlider item = items[i].slider;
            float x = left + i % columns * cell, y = top + i / columns * row, min = OneWay.Contains(item) ? 0f : -1f;
            ui.Label(parent, items[i].label, items[i].label, x, y, caption, 40, columns > 1 ? 18 : 22, true);
            Slider slider = Create(parent, items[i].label + " slider", x + caption, y + 3, cell - caption - reset - 34,
                Mathf.Max(min, session.Current.GetSlider(item)), value =>
                {
                    session.Edit(item, appearance => appearance.SetSlider(item, value));
                    changed();
                }, min);
            ui.Button(parent, "0", x + cell - reset - 18, y + 3, reset, 34, () => slider.value = 0f, size: 16);
        }
    }

    public static Slider Create(Transform parent, string name, float x, float y, float width, float value,
        UnityAction<float> changed, float min = -1f)
    {
        const float height = 34;
        RectTransform root = Rect(parent, name, x, y, width, height);
        Image hit = Solid(root, Color.clear);
        hit.raycastTarget = true;
        Solid(Rect(root, "Track", 0, height / 2 - 3, width, 6), Border);
        Solid(Rect(root, "Neutral mark", min < 0f ? width / 2 - 1 : 0, height / 2 - 9, 2, 18), Muted);

        RectTransform area = Rect(root, "Handle area", 0, 0, 0, 0);
        Fill(area);
        RectTransform handle = Rect(area, "Handle", 0, 0, 0, 0);
        handle.pivot = new Vector2(0.5f, 0.5f);
        handle.sizeDelta = new Vector2(16, 0);
        Image face = Solid(handle, Color.white);
        face.raycastTarget = true;

        var slider = root.gameObject.AddComponent<Slider>();
        slider.targetGraphic = face;
        ColorBlock states = slider.colors;
        states.normalColor = Orange;
        states.highlightedColor = new Color32(255, 190, 120, 255);
        states.selectedColor = TextColor;
        states.pressedColor = TextColor;
        slider.colors = states;
        slider.handleRect = handle;
        slider.minValue = min;
        slider.maxValue = 1f;
        slider.SetValueWithoutNotify(value);
        slider.onValueChanged.AddListener(changed);
        return slider;
    }
}
