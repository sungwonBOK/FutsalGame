using UnityEngine;
using static PregameControls;

/// <summary>메뉴와 경기 소개에 함께 쓰는 핵심 조작 안내. 실제 기본 키 설정과 같은 순서로 적는다.</summary>
internal static class PregameControlsGuide
{
    private static readonly (string key, string action)[] Items =
    {
        ("WASD", "이동"), ("SHIFT", "달리기"),
        ("좌클릭", "패스 / 펀치"), ("우클릭", "슛 / 크로스"),
        ("F", "태클"), ("E", "잡기"),
        ("Q", "방어"), ("SPACE", "회피"),
        ("R", "강화"), ("ESC", "일시정지")
    };

    public static void Build(PregameControls ui, RectTransform parent, float x, float y, float width, int columns,
        float rowHeight = 50)
    {
        float cell = width / columns;
        for (int i = 0; i < Items.Length; i++)
        {
            float left = x + i % columns * cell;
            float top = y + i / columns * rowHeight;
            RectTransform key = Rect(parent, "Key " + Items[i].key, left, top + 5, 86, rowHeight - 10);
            Solid(key, Surface);
            ui.Label(key, "Key", Items[i].key, 0, 0, 86, rowHeight - 10, 19, true, TextAnchor.MiddleCenter).color = Cyan;
            ui.Label(parent, Items[i].action, Items[i].action, left + 98, top, cell - 102, rowHeight, 20);
        }
    }
}
