using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static PregameControls;

/// <summary>
/// 카운트다운 직전에 두 팀과 핵심 조작을 보여 주는 화면.
/// 시간은 GameManager가 정하고, 여기서는 첫 카운트다운 문구가 나오면 사라지기만 한다.
/// </summary>
internal sealed class PregameMatchIntro : MonoBehaviour
{
    private const float EnterDuration = 0.35f;
    private const float ExitDuration = 0.25f;
    private const float SafetyTimeout = 10f;
    private const float SlideDistance = 900f;
    private const float CardCenter = 350f;
    private const int MaximumRows = 3;

    private static readonly Color BlueTop = new Color32(5, 129, 151, 245);
    private static readonly Color BlueBottom = new Color32(8, 74, 104, 245);
    private static readonly Color RedTop = new Color32(181, 76, 47, 245);
    private static readonly Color RedBottom = new Color32(136, 48, 37, 245);

    private CanvasGroup group;
    private RectTransform blue;
    private RectTransform red;
    private Vector2 blueHome;
    private Vector2 redHome;
    private float elapsed;
    private float exitElapsed;
    private bool leaving;

    public static void Play(Transform owner, PregameControls ui, LobbyController lobby, bool practice)
    {
        RectTransform root = Rect(owner, "Match intro", 0, 0, 0, 0);
        Canvas canvas = root.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;
        var scaler = root.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var blueNames = new List<string>();
        var redNames = new List<string>();
        if (practice)
        {
            blueNames.Add(PlayerNickname.Load());
            redNames.Add("AI");
        }
        else
        {
            foreach (TeamSlot slot in lobby.RoomSlots)
                if (slot.type != Occupant.Empty)
                    (slot.team == 0 ? blueNames : redNames).Add(PregameRosterNames.Describe(lobby, slot));
        }

        root.gameObject.AddComponent<PregameMatchIntro>().Build(ui, root, practice, blueNames, redNames);
    }

    private void Build(PregameControls ui, RectTransform root, bool practice, List<string> blueNames, List<string> redNames)
    {
        group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        RectTransform shade = Rect(root, "Shade", 0, 0, 0, 0);
        Fill(shade);
        Solid(shade, new Color(0.02f, 0.045f, 0.06f, 0.74f));

        RectTransform page = Rect(root, "Page", 0, 0, 1600, 900);
        page.anchorMin = page.anchorMax = page.pivot = new Vector2(0.5f, 0.5f);
        page.anchoredPosition = Vector2.zero;

        Text title = ui.Label(page, "Match title", practice ? "연습 경기" : "온라인 경기", 400, 562, 800, 60, 32, true,
            TextAnchor.MiddleCenter);
        title.color = Orange;
        int rows = Mathf.Clamp(Mathf.Max(blueNames.Count, redNames.Count), 1, MaximumRows);
        blue = BuildTeam(ui, page, "BLUE", 90, BlueTop, BlueBottom, blueNames, rows, TextAnchor.MiddleLeft);
        red = BuildTeam(ui, page, "RED", 860, RedTop, RedBottom, redNames, rows, TextAnchor.MiddleRight);
        blueHome = blue.anchoredPosition;
        redHome = red.anchoredPosition;
        ui.Label(page, "Versus", "VS", 700, CardCenter - 80, 200, 160, 74, true, TextAnchor.MiddleCenter);

        RectTransform guide = Frame(page, "Controls", 90, 640, 1420, 140);
        PregameControlsGuide.Build(ui, guide, 34, 16, 1370, 5, 54);
        Apply(0f);
    }

    private static RectTransform BuildTeam(PregameControls ui, RectTransform page, string title, float x, Color top,
        Color bottom, List<string> names, int rows, TextAnchor alignment)
    {
        // 두 팀 카드의 높이를 인원에 맞추고 화면 가운데 높이에 둔다.
        float height = 150 + rows * 62;
        RectTransform card = Rect(page, title, x, CardCenter - height * 0.5f, 650, height);
        Shape(card, top, bottom, title == "BLUE" ? 60 : -60);
        ui.Label(card, "Team name", title, 80, 24, 490, 76, 54, true, alignment);
        for (int i = 0; i < names.Count && i < rows; i++)
            ui.Label(card, "Player " + (i + 1), names[i], 80, 122 + i * 62, 490, 56, 31, true, alignment);
        return card;
    }

    private void Update()
    {
        elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        GameManager match = GameManager.Instance;
        if (!leaving && (elapsed >= SafetyTimeout || match == null || match.State != GameManager.MatchState.Kickoff
            || !string.IsNullOrEmpty(match.CenterMessage)))
            leaving = true;

        if (leaving)
        {
            exitElapsed += Time.unscaledDeltaTime;
            group.alpha = 1f - Mathf.Clamp01(exitElapsed / ExitDuration);
            if (exitElapsed >= ExitDuration)
                Destroy(gameObject);
            return;
        }

        Apply(Mathf.Clamp01(elapsed / EnterDuration));
    }

    private void Apply(float progress)
    {
        float remaining = Mathf.Pow(1f - progress, 3f);
        group.alpha = progress;
        blue.anchoredPosition = blueHome + Vector2.left * SlideDistance * remaining;
        red.anchoredPosition = redHome + Vector2.right * SlideDistance * remaining;
    }
}
