using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static PregameControls;

/// <summary>가운데(-1~1)나 왼쪽 끝(0~1)이 원래 모습인 슬라이더를 만든다.</summary>
internal static class AppearanceSliderControl
{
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
