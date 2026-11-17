using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static PregameControls;

public sealed partial class PregameMenu
{
    private const int RoomRowHeight = 71;
    private const int RoomRowGap = 10;
    private const int RoomListHeight = 392;

    private IReadOnlyList<MpsRoomDefinition> displayedRooms;
    private readonly List<Button> roomJoinButtons = new List<Button>();
    private RectTransform roomListContent;
    private ScrollRect roomListScroll;
    private Text browserStatus;
    private Text emptyRooms;
    private Button onlineBack;
    private Button onlineCreate;
    private Button onlineJoinCode;
    private Button onlineRefresh;

    private InputField roomName;
    private Button createBack;
    private Button createSubmit;
    private Text createStatus;
    private Button publicButton;
    private Button privateButton;
    private Button fewerPlayers;
    private Button morePlayers;
    private Text roomCapacity;
    private int maxPlayers = MpsRoomDefinition.MaximumPlayers;
    private bool privateRoom;

    private InputField codeInput;
    private Button codeBack;
    private Button codeSubmit;
    private Text codeStatus;
    private string statusAtPageOpen;

    private void BuildOnline()
    {
        onlineBack = Header("ONLINE", ShowMain);
        firstControl = onlineCreate = ui.Button(pageRoot, "CREATE ROOM", 90, 169, 685, 89,
            () => Show(Page.Create), true, 36);
        onlineJoinCode = ui.Button(pageRoot, "JOIN BY CODE", 805, 169, 705, 89,
            () => Show(Page.Code), size: 36);

        RectTransform panel = Frame(pageRoot, "Public rooms", 90, 300, 1420, 500);
        ui.Label(panel, "Public rooms heading", "PUBLIC ROOMS", 30, 16, 950, 71, 43, true);
        onlineRefresh = ui.Button(panel, "REFRESH", 1180, 23, 204, 48,
            () => _ = lobby.FindOnlineRoomsAsync(), size: 22);

        RectTransform scrollArea = Rect(panel, "Room list", 30, 92, 1358, RoomListHeight);
        roomListScroll = scrollArea.gameObject.AddComponent<ScrollRect>();
        roomListScroll.horizontal = false;
        roomListScroll.movementType = ScrollRect.MovementType.Clamped;
        roomListScroll.scrollSensitivity = 44;

        RectTransform viewport = Rect(scrollArea, "Viewport", 0, 0, 0, 0);
        Fill(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
        Solid(viewport, new Color32(0, 0, 0, 0)).raycastTarget = true;
        RectTransform content = Rect(viewport, "Rooms", 0, 0, 1358, RoomListHeight);
        roomListContent = content;
        roomListScroll.viewport = viewport;
        roomListScroll.content = content;

        emptyRooms = ui.Label(panel, "Empty rooms", "", 32, 160, 1350, 120, 28,
            alignment: TextAnchor.MiddleCenter);
        emptyRooms.color = Muted;
        browserStatus = ui.Label(pageRoot, "Status", "", 92, 808, 1418, 55, 23);
        browserStatus.color = Muted;
        displayedRooms = null;
        roomJoinButtons.Clear();
        UpdateOnline();
    }

    private void UpdateOnline()
    {
        IReadOnlyList<MpsRoomDefinition> currentRooms = lobby.RoomList;
        if (!ReferenceEquals(displayedRooms, currentRooms))
        {
            displayedRooms = currentRooms;
            RefreshRoomRows(currentRooms);
        }

        bool available = !lobby.IsRoomBusy;
        onlineBack.interactable = available;
        onlineCreate.interactable = available;
        onlineJoinCode.interactable = available;
        onlineRefresh.interactable = available;
        for (int i = 0; i < roomJoinButtons.Count; i++)
            roomJoinButtons[i].interactable = available && currentRooms[i].PlayerCount < currentRooms[i].MaxPlayers;

        bool isEmpty = currentRooms == null || currentRooms.Count == 0;
        string status = lobby.RoomStatus;
        if (emptyRooms.gameObject.activeSelf != isEmpty)
            emptyRooms.gameObject.SetActive(isEmpty);
        if (isEmpty)
            emptyRooms.text = string.IsNullOrEmpty(status) ? "No public rooms found." : status;
        browserStatus.text = isEmpty ? string.Empty : status;
        browserStatus.color = lobby.HasRoomConnectionProblem ? Orange : Muted;
    }

    private void RefreshRoomRows(IReadOnlyList<MpsRoomDefinition> rooms)
    {
        bool restoreFocus = events.currentSelectedGameObject != null
            && events.currentSelectedGameObject.transform.IsChildOf(roomListContent);
        for (int i = roomListContent.childCount - 1; i >= 0; i--)
        {
            GameObject row = roomListContent.GetChild(i).gameObject;
            row.SetActive(false);
            Destroy(row);
        }
        roomJoinButtons.Clear();

        if (rooms != null)
        {
            for (int i = 0; i < rooms.Count; i++)
            {
                MpsRoomDefinition room = rooms[i];
                Button row = ui.Button(roomListContent, "", 0, i * (RoomRowHeight + RoomRowGap), 1352, RoomRowHeight,
                    () => _ = lobby.JoinOnlineRoomAsync(room));
                row.gameObject.name = room.Name;
                ui.Label(row.transform, "Room name", room.Name, 32, 0, 925, RoomRowHeight, 31);
                ui.Label(row.transform, "Occupancy", $"{room.PlayerCount}/{room.MaxPlayers}", 1000, 0, 310,
                    RoomRowHeight, 30, alignment: TextAnchor.MiddleRight);
                row.gameObject.AddComponent<PregameScrollSelection>().Initialize(roomListScroll);
                roomJoinButtons.Add(row);
            }
        }

        float height = Mathf.Max((rooms?.Count ?? 0) * (RoomRowHeight + RoomRowGap) - RoomRowGap, RoomListHeight);
        roomListContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        roomListScroll.StopMovement();
        roomListScroll.verticalNormalizedPosition = 1;
        if (restoreFocus)
            events.SetSelectedGameObject(onlineRefresh.gameObject);
    }

    private void BuildCreate()
    {
        statusAtPageOpen = lobby.RoomStatus;
        createBack = Header("CREATE ROOM", () => Show(Page.Online));
        RectTransform panel = Frame(pageRoot, "Create form", 90, 199, 1420, 613);
        ui.Label(panel, "Room name label", "ROOM NAME", 35, 63, 247, 62, 25, true);
        firstControl = roomName = ui.Input(panel, "Room name", "Room name", 272, 63, 423, 32);
        roomName.SetTextWithoutNotify("Warehouse Scrim");

        ui.Label(panel, "Visibility label", "VISIBILITY", 35, 153, 247, 58, 25, true);
        publicButton = ui.Button(panel, "PUBLIC", 272, 153, 201, 57, () => SelectPrivacy(false), size: 23);
        privateButton = ui.Button(panel, "PRIVATE", 489, 153, 206, 57, () => SelectPrivacy(true), size: 23);
        SelectPrivacy(privateRoom);

        ui.Label(panel, "Capacity label", "MAX PLAYERS", 35, 238, 247, 58, 25, true);
        fewerPlayers = ui.Button(panel, "−", 272, 238, 78, 57, () => SetCapacity(maxPlayers - 1), size: 28);
        morePlayers = ui.Button(panel, "+", 617, 238, 78, 57, () => SetCapacity(maxPlayers + 1), size: 28);
        RectTransform players = Rect(panel, "Capacity", 363, 238, 241, 57);
        Solid(players, Surface);
        roomCapacity = ui.Label(players, "Value", "", 0, 0, 241, 57, 30, alignment: TextAnchor.MiddleCenter);
        SetCapacity(maxPlayers);

        createStatus = ui.Label(panel, "Status", "", 36, 320, 660, 92, 23);
        createSubmit = ui.Button(panel, "CREATE ROOM", 35, 451, 660, 89,
            () => _ = lobby.CreateOnlineRoomAsync(roomName.text.Trim(), maxPlayers, privateRoom), true, 36);
        roomName.onValueChanged.AddListener(_ => UpdateCreate());

        RectTransform preview = Frame(panel, "Warehouse preview", 746, 54, 633, 484);
        RectTransform previewBounds = Rect(preview, "Photo bounds", 2, 2, 629, 390);
        previewBounds.gameObject.AddComponent<RectMask2D>();
        if (backdrop != null)
        {
            RectTransform photo = Rect(previewBounds, "Warehouse photo", 0, 0, 0, 0);
            Fill(photo);
            AddWarehouseImage(photo);
        }
        else
        {
            Shape(previewBounds, new Color32(34, 52, 61, 255), new Color32(20, 75, 79, 255));
        }
        Shape(Rect(preview, "Map name background", 2, 391, 629, 91),
            new Color32(13, 38, 46, 255), new Color32(8, 23, 32, 255));
        ui.Label(preview, "Map name", "WAREHOUSE", 29, 402, 570, 59, 36, true);
        UpdateCreate();
    }

    private void SelectPrivacy(bool isPrivate)
    {
        privateRoom = isPrivate;
        publicButton.GetComponentInChildren<Text>().color = isPrivate ? Muted : Cyan;
        privateButton.GetComponentInChildren<Text>().color = isPrivate ? Cyan : Muted;
    }

    private void SetCapacity(int capacity)
    {
        maxPlayers = Mathf.Clamp(capacity, MpsRoomDefinition.MinimumPlayers, MpsRoomDefinition.MaximumPlayers);
        roomCapacity.text = maxPlayers.ToString();
        fewerPlayers.interactable = maxPlayers > MpsRoomDefinition.MinimumPlayers;
        morePlayers.interactable = maxPlayers < MpsRoomDefinition.MaximumPlayers;
    }

    private void UpdateCreate()
    {
        bool available = !lobby.IsRoomBusy;
        createBack.interactable = available;
        roomName.interactable = available;
        publicButton.interactable = available;
        privateButton.interactable = available;
        fewerPlayers.interactable = available && maxPlayers > MpsRoomDefinition.MinimumPlayers;
        morePlayers.interactable = available && maxPlayers < MpsRoomDefinition.MaximumPlayers;
        createSubmit.interactable = available && !string.IsNullOrWhiteSpace(roomName.text);
        ShowFormStatus(createStatus);
    }

    private void BuildCode()
    {
        statusAtPageOpen = lobby.RoomStatus;
        codeBack = Header("JOIN BY CODE", () => Show(Page.Online));
        RectTransform panel = Frame(pageRoot, "Join form", 90, 200, 800, 367);
        ui.Label(panel, "Code label", "ROOM CODE", 36, 34, 725, 55, 29, true);
        firstControl = codeInput = ui.Input(panel, "Room code", "Enter invite code", 36, 103, 728, 12);
        codeInput.onValidateInput = (_, _, character) =>
        {
            char upper = char.ToUpperInvariant(character);
            return (upper >= 'A' && upper <= 'Z') || (upper >= '0' && upper <= '9') ? upper : '\0';
        };
        codeSubmit = ui.Button(panel, "JOIN ROOM", 36, 200, 728, 85,
            () => _ = lobby.JoinOnlineByCodeAsync(codeInput.text.Trim().ToUpperInvariant()), true, 33);
        codeStatus = ui.Label(panel, "Status", "", 36, 294, 728, 64, 23);
        codeInput.onValueChanged.AddListener(_ => UpdateCode());
        UpdateCode();
    }

    private void UpdateCode()
    {
        bool available = !lobby.IsRoomBusy;
        codeBack.interactable = available;
        codeInput.interactable = available;
        codeSubmit.interactable = available && !string.IsNullOrWhiteSpace(codeInput.text);
        ShowFormStatus(codeStatus);
    }

    private void ShowFormStatus(Text label)
    {
        string status = lobby.RoomStatus;
        label.text = status == statusAtPageOpen && !lobby.IsRoomBusy ? "" : status;
        label.color = lobby.HasRoomConnectionProblem ? Orange : Muted;
    }
}
