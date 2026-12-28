using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static PregameControls;

public sealed partial class PregameMenu
{
    private const int VisibleTeamSlots = 5;

    private sealed class RosterRow
    {
        public GameObject Root;
        public Text OccupantName;
        public Text Ready;
        public Button AiButton;
        public Text AiCaption;
        public int SlotIndex;
        public bool IsAi;
    }

    private RosterRow[][] teamRows;
    private Button[] teamButtons;
    private Text[] teamButtonCaptions;
    private Text roomHeading;
    private Text roomCodeText;
    private Button copyRoomCode;
    private Text copyCodeCaption;
    private Button mainAction;
    private Text mainActionCaption;
    private Button cancelReadyButton;
    private Button fillAiButton;
    private Button leaveButton;
    private Button retryButton;
    private Text readyCount;
    private Text roomHint;
    private Text connectionHint;
    private float copiedUntil;
    private bool startRequested;

    private void BuildRoom()
    {
        RectTransform header = Frame(pageRoot, "Room heading", 90, 60, 1420, 106);
        roomHeading = ui.Label(header, "Room name", "", 30, 0, 855, 106, 54, true);
        roomHeading.resizeTextForBestFit = true;
        roomHeading.resizeTextMinSize = 29;
        roomHeading.resizeTextMaxSize = 54;
        roomCodeText = ui.Label(header, "Room code", "", 875, 0, 358, 106, 26, true, TextAnchor.MiddleRight);
        copyRoomCode = ui.Button(header, "복사", 1264, 27, 125, 50, () =>
        {
            GUIUtility.systemCopyBuffer = lobby.RoomCode;
            copiedUntil = Time.unscaledTime + 2f;
        }, size: 22);
        copyCodeCaption = copyRoomCode.GetComponentInChildren<Text>();
        copiedUntil = 0;
        startRequested = false;

        teamRows = new RosterRow[2][];
        teamButtons = new Button[2];
        teamButtonCaptions = new Text[2];
        BuildTeam(0, "BLUE", 90, new Color32(5, 129, 151, 255), new Color32(8, 74, 104, 255));
        BuildTeam(1, "RED", 815, new Color32(181, 76, 47, 255), new Color32(136, 48, 37, 255));

        RectTransform footer = Frame(pageRoot, "Action bar", 90, 684, 1420, 131);
        readyCount = ui.Label(footer, "Ready count", "", 29, 14, 470, 50, 30, true);
        roomHint = ui.Label(footer, "Start status", "", 29, 62, 480, 56, 19);
        roomHint.color = Muted;

        fillAiButton = ui.Button(footer, "빈자리 AI로 채우기", 520, 38, 232, 56, lobby.FillRoomWithAi, size: 20);
        retryButton = ui.Button(footer, "다시 연결", 520, 38, 232, 56,
            () => _ = lobby.RefreshRoomConnection(), size: 21);
        cancelReadyButton = ui.Button(footer, "준비 취소", 766, 38, 140, 56, lobby.ToggleRoomReady, size: 20);
        leaveButton = ui.Button(footer, "나가기", 920, 38, 116, 56,
            () => _ = lobby.LeaveRoomAsync(), size: 20);
        firstControl = mainAction = ui.Button(footer, "준비하기", 1054, 20, 341, 91, RunMainAction, true, 34);
        mainActionCaption = mainAction.GetComponentInChildren<Text>();

        connectionHint = ui.Label(pageRoot, "Room connection status", "", 119, 818, 1370, 65, 23);
        UpdateRoom();
        if (!mainAction.interactable)
            firstControl = leaveButton;
    }

    private void BuildTeam(byte team, string title, int x, Color top, Color bottom)
    {
        RectTransform card = Frame(pageRoot, title, x, 196, 695, 460);
        Shape(Rect(card, "Team color", 2, 2, 691, 63), top, bottom);
        ui.Label(card, "Team name", title, 25, 0, 420, 63, 42, true);
        Shape(Rect(card, "Accent stripe", 611, 2, 48, 63), new Color(1, 1, 1, 0.20f),
            new Color(1, 1, 1, 0.07f), 20);

        RosterRow[] rows = new RosterRow[VisibleTeamSlots];
        for (int i = 0; i < rows.Length; i++)
        {
            RectTransform rowParent = Rect(card, "Roster slot " + (i + 1), 17, 80 + i * 59, 661, 52);
            Solid(rowParent, Surface);
            var row = new RosterRow
            {
                Root = rowParent.gameObject,
                OccupantName = ui.Label(rowParent, "Occupant", "", 18, 0, 400, 52, 24, true),
                Ready = ui.Label(rowParent, "Ready state", "", 422, 0, 214, 52, 21,
                    alignment: TextAnchor.MiddleRight)
            };
            row.AiButton = ui.Button(rowParent, "AI 넣기", 460, 8, 184, 37,
                () => lobby.SetRoomAi(row.SlotIndex, !row.IsAi), size: 17);
            row.AiCaption = row.AiButton.GetComponentInChildren<Text>();
            rows[i] = row;
        }

        teamRows[team] = rows;
        teamButtons[team] = ui.Button(card, title + " 팀으로 이동", 17, 390, 661, 51,
            () => lobby.ChooseRoomTeam(team), size: 24);
        teamButtonCaptions[team] = teamButtons[team].GetComponentInChildren<Text>();
    }

    private void UpdateRoom()
    {
        roomHeading.text = lobby.RoomTitle;
        string code = lobby.RoomCode;
        bool hasCode = !string.IsNullOrEmpty(code);
        roomCodeText.text = hasCode ? "방 코드  " + code : "";
        copyRoomCode.gameObject.SetActive(hasCode);
        copyCodeCaption.text = Time.unscaledTime < copiedUntil ? "복사됨" : "복사";

        bool available = !lobby.IsRoomBusy;
        bool problem = lobby.HasRoomConnectionProblem;
        bool isHost = lobby.IsRoomHost;
        bool requiresReady = lobby.OnlineMatchNeedsReady;
        IReadOnlyList<TeamSlot> slots = lobby.RoomSlots;
        UpdateTeam(0, "BLUE", available, isHost, requiresReady, slots);
        UpdateTeam(1, "RED", available, isHost, requiresReady, slots);

        readyCount.text = requiresReady
            ? $"준비 {lobby.ReadyPlayers} / {lobby.ConnectedPlayers}"
            : $"참가 {lobby.ConnectedPlayers}명";
        UpdateMainAction(available, isHost, requiresReady);
        fillAiButton.gameObject.SetActive(isHost && lobby.HasOpenSlots);
        fillAiButton.interactable = available;
        leaveButton.interactable = available;
        retryButton.gameObject.SetActive(lobby.CanRetryRoomConnection);
        retryButton.interactable = available;
        roomHint.text = isHost && !requiresReady && lobby.CanStartOnlineMatch
            ? "코드를 보내 친구를 초대하세요. 시작하면 더 들어올 수 없습니다."
            : lobby.MatchStartHint;
        connectionHint.text = lobby.RoomStatus;
        connectionHint.color = problem ? Orange : Muted;
    }

    /// <summary>지금 해야 할 행동 하나만 크게 보여 준다: 준비하기, 그다음 방장은 경기 시작.</summary>
    private void UpdateMainAction(bool available, bool isHost, bool requiresReady)
    {
        bool mustReady = requiresReady && !lobby.IsLocalReady;
        startRequested &= !available;
        mainActionCaption.text = startRequested ? "시작하는 중…"
            : mustReady ? "준비하기" : isHost ? "경기 시작" : "시작 대기 중";
        bool wasInteractable = mainAction.interactable;
        mainAction.interactable = available && (mustReady || lobby.CanStartOnlineMatch);
        // 잠긴 동안 선택이 나가기로 옮겨 갔다면 되돌려, Enter를 눌렀을 때 방을 나가지 않게 한다.
        if (!wasInteractable && mainAction.interactable && events.currentSelectedGameObject == leaveButton.gameObject)
            events.SetSelectedGameObject(mainAction.gameObject);
        cancelReadyButton.gameObject.SetActive(requiresReady && lobby.IsLocalReady);
        cancelReadyButton.interactable = available;
    }

    private void RunMainAction()
    {
        if (lobby.OnlineMatchNeedsReady && !lobby.IsLocalReady)
            lobby.ToggleRoomReady();
        else
        {
            startRequested = true;
            lobby.StartRoomMatch();
        }
    }

    private void UpdateTeam(int team, string name, bool available, bool isHost, bool requiresReady,
        IReadOnlyList<TeamSlot> slots)
    {
        RosterRow[] rows = teamRows[team];
        int next = 0;
        bool hasOpenSlot = false;
        bool playerIsOnTeam = false;
        for (int i = 0; i < slots.Count && next < rows.Length; i++)
        {
            TeamSlot slot = slots[i];
            if (slot.team != team)
                continue;

            RosterRow row = rows[next++];
            row.SlotIndex = i;
            row.IsAi = slot.type == Occupant.AI;
            bool human = slot.type == Occupant.Human;
            bool local = human && slot.clientId == lobby.LocalRoomClientId;
            bool ready = human && lobby.IsRoomPlayerReady(slot.clientId);
            playerIsOnTeam |= local;
            hasOpenSlot |= slot.type == Occupant.Empty;

            row.Root.SetActive(true);
            row.OccupantName.text = DescribeOccupant(slot, local);
            row.OccupantName.color = slot.type == Occupant.Empty ? Muted : TextColor;
            row.Ready.text = human && requiresReady ? (ready ? "준비 완료" : "준비 중") : "";
            row.Ready.color = ready ? Cyan : Muted;
            row.AiButton.gameObject.SetActive(isHost && !human);
            row.AiButton.interactable = available;
            row.AiCaption.text = row.IsAi ? "AI 빼기" : "AI 넣기";
        }

        for (int i = next; i < rows.Length; i++)
            rows[i].Root.SetActive(false);

        teamButtons[team].interactable = available && hasOpenSlot && !playerIsOnTeam;
        teamButtonCaptions[team].text = playerIsOnTeam ? "내 팀" : hasOpenSlot ? name + " 팀으로 이동" : "자리 없음";
    }

    private string DescribeOccupant(TeamSlot slot, bool isLocal)
    {
        if (slot.type == Occupant.Empty)
            return "빈자리";
        string name = PregameRosterNames.Describe(lobby, slot);
        if (slot.type == Occupant.Human && slot.clientId == lobby.RoomHostClientId)
            name += "  ·  방장";
        return isLocal ? name + "  ·  나" : name;
    }
}
