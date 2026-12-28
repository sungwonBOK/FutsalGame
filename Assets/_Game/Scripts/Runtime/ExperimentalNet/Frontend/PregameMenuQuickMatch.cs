using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using static PregameControls;

public sealed partial class PregameMenu
{
    private const float SearchBarWidth = 640;

    private Task<bool> quickMatch;
    private Button quickBack;
    private Button quickRetry;
    private Button quickBrowse;
    private Text quickStatus;
    private RectTransform quickBar;

    private void OpenQuickMatch()
    {
        Show(Page.QuickMatch);
        SearchQuickMatch();
    }

    private bool IsQuickMatchSearching => lobby.IsRoomBusy || (quickMatch != null && !quickMatch.IsCompleted);

    private void SearchQuickMatch()
    {
        if (IsQuickMatchSearching)
            return;
        quickMatch = lobby.QuickMatchAsync(PlayerNickname.Load() + "의 방");
        UpdateQuickMatch();
    }

    private void BuildQuickMatch()
    {
        quickMatch = null;
        firstControl = quickBack = Header("빠른 시작", ShowMain);
        RectTransform panel = Frame(pageRoot, "Quick match", 400, 290, 800, 320);
        quickStatus = ui.Label(panel, "Status", "", 60, 44, 680, 100, 29, true, TextAnchor.MiddleCenter);
        RectTransform track = Rect(panel, "Search track", 80, 168, SearchBarWidth, 6);
        Solid(track, Surface);
        track.gameObject.AddComponent<RectMask2D>();
        quickBar = Rect(track, "Search bar", 0, 0, 170, 6);
        Solid(quickBar, Orange);
        quickRetry = ui.Button(panel, "다시 시도", 80, 206, 310, 70, SearchQuickMatch, true, 26);
        quickBrowse = ui.Button(panel, "방 목록 보기", 410, 206, 310, 70, OpenOnline, size: 26);
    }

    private void UpdateQuickMatch()
    {
        bool searching = IsQuickMatchSearching;
        quickBack.interactable = !searching;
        quickRetry.gameObject.SetActive(!searching);
        quickBrowse.gameObject.SetActive(!searching);
        quickBar.parent.gameObject.SetActive(searching);
        // 검색 사이의 짧은 대기에는 "공개방이 없습니다"가 실패처럼 보이지 않게 한다.
        quickStatus.text = searching
            ? lobby.IsRoomBusy ? lobby.RoomStatus : "함께할 상대를 찾는 중입니다…"
            : string.IsNullOrEmpty(lobby.RoomStatus) ? "들어갈 방을 찾지 못했습니다." : lobby.RoomStatus;
        quickStatus.color = searching ? TextColor : Orange;

        float travel = Mathf.PingPong(Time.unscaledTime * 0.8f, 1f);
        quickBar.anchoredPosition = new Vector2(Mathf.SmoothStep(0f, SearchBarWidth - quickBar.sizeDelta.x, travel), 0f);
    }
}
