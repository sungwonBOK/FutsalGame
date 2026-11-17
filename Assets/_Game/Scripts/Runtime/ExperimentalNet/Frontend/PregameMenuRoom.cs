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
    private Button readyButton;
    private Text readyButtonCaption;
    private Button startButton;
    private Button leaveButton;
    private Button retryButton;
    private Text readyCount;
    private Text roomHint;
    private Text connectionHint;
    private float copiedUntil;

    private void BuildRoom()
    {
        RectTransform header = Frame(pageRoot, "Room heading", 90, 60, 1420, 106);
        roomHeading = ui.Label(header, "Room name", "", 30, 0, 855, 106, 54, true);
        roomHeading.resizeTextForBestFit = true;
        roomHeading.resizeTextMinSize = 29;
        roomHeading.resizeTextMaxSize = 54;
        roomCodeText = ui.Label(header, "Room code", "", 875, 0, 358, 106, 26, true, TextAnchor.MiddleRight);
        copyRoomCode = ui.Button(header, "COPY", 1264, 27, 125, 50, () =>
        {
            GUIUtility.systemCopyBuffer = lobby.RoomCode;
            copiedUntil = Time.unscaledTime + 2f;
        }, size: 22);
        copyCodeCaption = copyRoomCode.GetComponentInChildren<Text>();
        copiedUntil = 0;

        teamRows = new RosterRow[2][];
        teamButtons = new Button[2];
        teamButtonCaptions = new Text[2];
        BuildTeam(0, "BLUE", 90, new Color32(5, 129, 151, 255), new Color32(8, 74, 104, 255));
        BuildTeam(1, "RED", 815, new Color32(181, 76, 47, 255), new Color32(136, 48, 37, 255));

        RectTransform footer = Frame(pageRoot, "Action bar", 90, 684, 1420, 131);
        readyCount = ui.Label(footer, "Ready count", "", 29, 7, 330, 59, 33, true);
        roomHint = ui.Label(footer, "Start status", "", 29, 65, 825, 48, 23);
        roomHint.color = Muted;

        firstControl = readyButton = ui.Button(footer, "READY", 473, 22, 196, 54,
            lobby.ToggleRoomReady, size: 23);
        readyButtonCaption = readyButton.GetComponentInChildren<Text>();
        retryButton = ui.Button(footer, "RETRY", 686, 22, 164, 54,
            () => _ = lobby.RefreshRoomConnection(), size: 23);
        leaveButton = ui.Button(footer, "LEAVE", 871, 22, 153, 70,
            () => _ = lobby.LeaveRoomAsync(), size: 24);
        startButton = ui.Button(footer, "START MATCH", 1036, 16, 359, 83,
            lobby.StartRoomMatch, true, 33);

        connectionHint = ui.Label(pageRoot, "Room connection status", "", 119, 818, 1370, 65, 23);
        UpdateRoom();
        if (!readyButton.interactable)
            firstControl = startButton.gameObject.activeSelf && startButton.interactable ? startButton : leaveButton;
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
            row.AiButton = ui.Button(rowParent, "ADD AI", 460, 8, 184, 37,
                () => lobby.SetRoomAi(row.SlotIndex, !row.IsAi), size: 17);
            row.AiCaption = row.AiButton.GetComponentInChildren<Text>();
            rows[i] = row;
        }

        teamRows[team] = rows;
        teamButtons[team] = ui.Button(card, "JOIN " + title, 17, 390, 661, 51,
            () => lobby.ChooseRoomTeam(team), size: 24);
        teamButtonCaptions[team] = teamButtons[team].GetComponentInChildren<Text>();
    }

    private void UpdateRoom()
    {
        roomHeading.text = lobby.RoomTitle;
        string code = lobby.RoomCode;
        bool hasCode = !string.IsNullOrEmpty(code);
        roomCodeText.text = hasCode ? "CODE  " + code : "";
        copyRoomCode.gameObject.SetActive(hasCode);
        copyCodeCaption.text = Time.unscaledTime < copiedUntil ? "COPIED" : "COPY";

        bool available = !lobby.IsRoomBusy;
        bool problem = lobby.HasRoomConnectionProblem;
        bool isHost = lobby.IsRoomHost;
        bool requiresReady = lobby.OnlineMatchNeedsReady;
        IReadOnlyList<TeamSlot> slots = lobby.RoomSlots;
        UpdateTeam(0, "BLUE", available, isHost, requiresReady, slots);
        UpdateTeam(1, "RED", available, isHost, requiresReady, slots);

        readyCount.text = requiresReady
            ? $"{lobby.ReadyPlayers}/{lobby.ConnectedPlayers} READY"
            : $"{lobby.ConnectedPlayers} {(lobby.ConnectedPlayers == 1 ? "PLAYER" : "PLAYERS")}";
        readyButtonCaption.text = lobby.IsLocalReady ? "CANCEL READY" : "READY";
        readyButton.interactable = available && requiresReady;
        startButton.gameObject.SetActive(isHost);
        startButton.interactable = available && lobby.CanStartOnlineMatch;
        leaveButton.interactable = available;
        retryButton.gameObject.SetActive(lobby.CanRetryRoomConnection);
        retryButton.interactable = available;
        roomHint.text = lobby.MatchStartHint;
        connectionHint.text = lobby.RoomStatus;
        connectionHint.color = problem ? Orange : Muted;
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
            row.Ready.text = human && requiresReady ? (ready ? "READY" : "NOT READY") : "";
            row.Ready.color = ready ? Cyan : Muted;
            row.AiButton.gameObject.SetActive(isHost && !human);
            row.AiButton.interactable = available;
            row.AiCaption.text = row.IsAi ? "REMOVE AI" : "ADD AI";
        }

        for (int i = next; i < rows.Length; i++)
            rows[i].Root.SetActive(false);

        teamButtons[team].interactable = available && hasOpenSlot && !playerIsOnTeam;
        teamButtonCaptions[team].text = playerIsOnTeam ? "YOUR TEAM" : hasOpenSlot ? "JOIN " + name : "TEAM FULL";
    }

    private string DescribeOccupant(TeamSlot slot, bool isLocal)
    {
        switch (slot.type)
        {
            case Occupant.Empty: return "OPEN SLOT";
            case Occupant.AI: return "AI";
            default:
                if (slot.clientId == lobby.RoomHostClientId)
                    return isLocal ? "HOST  ·  YOU" : "HOST";
                return isLocal ? "YOU" : $"PLAYER {slot.clientId}";
        }
    }
}
