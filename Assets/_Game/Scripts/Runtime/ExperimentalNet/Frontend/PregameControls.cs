using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

internal sealed class PregameControls
{
    public static readonly Color TextColor = new Color32(240, 245, 247, 255);
    public static readonly Color Muted = new Color32(163, 181, 188, 255);
    public static readonly Color Border = new Color32(56, 84, 94, 255);
    public static readonly Color Panel = new Color32(10, 19, 25, 242);
    public static readonly Color Surface = new Color32(22, 39, 46, 255);
    public static readonly Color Orange = new Color32(255, 146, 42, 255);
    public static readonly Color Cyan = new Color32(64, 213, 227, 255);

    private readonly Font body;
    private readonly Font display;

    public PregameControls()
    {
        Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        body = Resources.Load<Font>("Pregame/BodyFont") ?? fallback;
        display = Resources.Load<Font>("Pregame/DisplayFont") ?? fallback;
    }

    public static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
    {
        var child = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)child.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    public static void Fill(RectTransform rect, float inset = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    public static Image Solid(RectTransform rect, Color color)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    public static RectTransform Frame(Transform parent, string name, float x, float y, float width, float height)
    {
        RectTransform frame = Rect(parent, name, x, y, width, height);
        Solid(frame, Border);
        RectTransform interior = Rect(frame, "Panel", 0, 0, 0, 0);
        Fill(interior, 2);
        Solid(interior, Panel);
        return frame;
    }

    public static PregameShape Shape(RectTransform rect, Color top, Color bottom, float slant = 0)
    {
        var graphic = rect.gameObject.AddComponent<PregameShape>();
        graphic.color = top;
        graphic.LowerColor = bottom;
        graphic.Slant = slant;
        graphic.raycastTarget = false;
        return graphic;
    }

    public Text Label(Transform parent, string name, string value, float x, float y, float width, float height,
        int size, bool heading = false, TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        var text = Rect(parent, name, x, y, width, height).gameObject.AddComponent<Text>();
        text.font = heading ? display : body;
        text.fontStyle = heading ? FontStyle.BoldAndItalic : FontStyle.Normal;
        text.fontSize = size;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.color = TextColor;
        text.supportRichText = false;
        text.raycastTarget = false;
        text.text = value;
        return text;
    }

    public Button Button(Transform parent, string label, float x, float y, float width, float height,
        UnityAction action, bool primary = false, int size = 30)
    {
        RectTransform rect = Rect(parent, label, x, y, width, height);
        float slant = height >= 54 ? 14f : 5f;
        PregameShape face = Shape(rect,
            primary ? Orange : new Color32(33, 56, 65, 255),
            primary ? new Color32(234, 89, 13, 255) : new Color32(12, 24, 31, 255), slant);
        face.raycastTarget = true;
        face.BorderWidth = 2;
        face.BorderColor = primary ? new Color32(255, 171, 80, 255) : Border;

        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        ColorBlock states = button.colors;
        states.colorMultiplier = 1.35f;
        states.normalColor = new Color32(189, 189, 189, 255);
        states.highlightedColor = new Color32(233, 246, 255, 255);
        states.selectedColor = new Color32(255, 248, 228, 255);
        states.pressedColor = new Color32(220, 174, 134, 255);
        states.disabledColor = new Color32(126, 116, 101, 255);
        button.colors = states;
        button.onClick.AddListener(action);

        Text caption = Label(rect, "Caption", label, 0, 0, width, height, size, true, TextAnchor.MiddleCenter);
        caption.color = primary ? new Color32(22, 12, 7, 255) : TextColor;
        return button;
    }

    public InputField Input(Transform parent, string name, string placeholder, float x, float y, float width, int limit)
    {
        const float height = 62;
        RectTransform outer = Rect(parent, name, x, y, width, height);
        Image outline = Solid(outer, Border);
        outline.raycastTarget = true;
        Solid(Rect(outer, "Fill", 2, 2, width - 4, height - 4), Surface);

        RectTransform textArea = Rect(outer, "Text area", 16, 0, width - 32, height);
        textArea.gameObject.AddComponent<RectMask2D>();
        Text text = Label(textArea, "Value", "", 0, 0, width - 32, height, 27);
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        Text hint = Label(textArea, "Placeholder", placeholder, 0, 0, width - 32, height, 27);
        hint.color = Muted;

        var field = outer.gameObject.AddComponent<InputField>();
        field.targetGraphic = outline;
        field.textComponent = text;
        field.placeholder = hint;
        field.characterLimit = limit;
        field.customCaretColor = true;
        field.caretColor = TextColor;
        field.selectionColor = new Color32(57, 130, 147, 255);
        field.shouldActivateOnSelect = false;
        return field;
    }
}
