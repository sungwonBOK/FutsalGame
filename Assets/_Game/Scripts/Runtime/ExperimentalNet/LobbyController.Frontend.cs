using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class LobbyController
{
    private const double RoomConnectTimeout = 20;
    private const int QuickMatchJoinAttempts = 3;
    // 씬을 다시 불러와도 UDP가 막힌 네트워크라는 사실을 기억한다.
    private static readonly RelayRoutePolicy RelayRoute =
        new RelayRoutePolicy(Environment.GetEnvironmentVariable("FUTSAL_RELAY_PROTOCOL"));
    private PregameMenu menu;
    private MpsSessionRoomService roomService;
    private MpsRoomDefinition activeRoom;
    private MpsRoomDefinition[] roomList = Array.Empty<MpsRoomDefinition>();
    private string roomStatus = string.Empty;
    private bool roomBusy;
    private bool roomSearchFailed;
    private bool lanMenu;
    private bool practiceStarted;
    private bool hadRoomConnection;
    private double meshPendingSince;
    private double nextSignalingRegistrationAt;
    private List<TeamSlot> visibleSlots;

    public string RoomTitle => activeRoom?.Name ?? "LAN 방";
    public string RoomCode => roomService?.ActiveSession?.Code ?? string.Empty;
    public string RoomStatus => string.IsNullOrEmpty(roomStatus) && IsInRoom && p2pConnections?.HasRelayedPeer == true
        ? "직접 연결되지 않는 플레이어와는 방장을 거쳐 연결합니다. 반응이 조금 느릴 수 있습니다."
        : roomStatus;
    public IReadOnlyList<MpsRoomDefinition> RoomList => roomList;
    public IReadOnlyList<TeamSlot> RoomSlots => visibleSlots ??= SnapshotSlots();
    public bool IsRoomBusy => roomBusy;
    public bool IsInRoom => IsSpawned && NetworkManager != null && NetworkManager.IsListening
        && (IsServer || NetworkManager.IsConnectedClient) && (!usesMpsRelaySession || activeRoom != null);
    public bool IsMatchPlaying => IsInRoom && matchStarted.Value;
    public bool IsRoomHost => IsInRoom && IsServer;
    public ulong LocalRoomClientId => NetworkManager != null ? NetworkManager.LocalClientId : ulong.MaxValue;
    public ulong RoomHostClientId => Unity.Netcode.NetworkManager.ServerClientId;
    public int ReadyPlayers => IsInRoom ? gameReadyClientIds.Count : 0;
    public int ConnectedPlayers => !IsInRoom ? 0 : IsServer ? NetworkManager.ConnectedClientsIds.Count
        : roomService?.ActiveSession?.PlayerCount ?? p2pParticipantClientIds.Count;
    public bool IsLocalReady => IsRoomPlayerReady(LocalRoomClientId);
    public bool OnlineMatchNeedsReady => LobbyStartGate.NeedsReady(IsInRoom, ConnectedPlayers, usesMpsRelaySession);
    public bool CanStartOnlineMatch => IsRoomHost && !roomBusy && string.IsNullOrEmpty(GetStartBlockReason());
    public bool HasRoomConnectionProblem => LobbyStartGate.HasConnectionProblem(
        IsInRoom, IsMatchPlaying, OnlineMatchNeedsReady, p2pConnections?.HasFailedPeer == true,
        IsGameplayConnectionReady(), Time.realtimeSinceStartupAsDouble - meshPendingSince);
    public bool CanRetryRoomConnection => HasRoomConnectionProblem && usesMpsRelaySession && !IsRoomHost;
    public string MatchStartHint => GetStartBlockReason();

    private void Start()
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            return;
        menu = gameObject.AddComponent<PregameMenu>();
        menu.Initialize(this, OpenLegacyLanMenu);
    }

    private void Update()
    {
        if (IsInRoom)
        {
            if (!hadRoomConnection)
                meshPendingSince = Time.realtimeSinceStartupAsDouble;
            hadRoomConnection = true;

            if (!IsServer && !matchStarted.Value && p2pConnections != null
                && !p2pParticipantClientIds.Contains(LocalRoomClientId)
                && Time.realtimeSinceStartupAsDouble >= nextSignalingRegistrationAt)
            {
                nextSignalingRegistrationAt = Time.realtimeSinceStartupAsDouble + 1;
                RegisterSignalingRpc(p2pRoomId);
            }

            if (IsGameplayConnectionReady())
                meshPendingSince = Time.realtimeSinceStartupAsDouble;
        }
        else if (hadRoomConnection && !roomBusy)
        {
            _ = CloseDisconnectedRoomAsync();
        }
    }

    public bool IsRoomPlayerReady(ulong clientId) => IsInRoom && gameReadyClientIds.Contains(clientId);

    public Task<bool> CreateOnlineRoomAsync(string name, int maxPlayers, bool isPrivate) =>
        EnterOnlineRoomAsync(() => GetRoomService().CreateRoomAsync(name, maxPlayers, isPrivate), "방을 만드는 중입니다…");

    public Task<bool> JoinOnlineRoomAsync(MpsRoomDefinition room) =>
        EnterOnlineRoomAsync(() => GetRoomService().JoinRoomAsync(room?.Id), "방에 들어가는 중입니다…");

    public Task<bool> JoinOnlineByCodeAsync(string code) =>
        EnterOnlineRoomAsync(() => GetRoomService().JoinByCodeAsync(code), "방 코드를 확인하는 중입니다…", joiningByCode: true);

    /// <summary>들어갈 수 있는 공개방에 바로 참가하고, 없으면 새 공개방을 만든다.</summary>
    public async Task<bool> QuickMatchAsync(string newRoomName)
    {
        await FindOnlineRoomsAsync();
        if (this == null || roomBusy || IsInRoom || practiceStarted)
            return false;
        if (roomSearchFailed)
            return false;

        List<MpsRoomDefinition> candidates = QuickMatchPolicy.OrderCandidates(roomList);
        if (candidates.Count == 0)
        {
            // 두 사람이 동시에 눌러 각자 방을 만드는 일을 줄이려고, 서로 다른 시간만큼 기다린 뒤 한 번 더 찾는다.
            await Task.Delay(UnityEngine.Random.Range(1000, 3000));
            if (this == null || roomBusy || IsInRoom || practiceStarted)
                return false;
            await FindOnlineRoomsAsync();
            if (this == null || roomBusy || IsInRoom || practiceStarted || roomSearchFailed)
                return false;
            candidates = QuickMatchPolicy.OrderCandidates(roomList);
        }

        for (int i = 0; i < candidates.Count && i < QuickMatchJoinAttempts; i++)
        {
            // 목록을 받은 뒤 방이 차거나 닫혔을 수 있으므로 다음 방으로 넘어간다.
            if (await JoinOnlineRoomAsync(candidates[i]))
                return true;
            if (this == null)
                return false;
        }

        return await CreateOnlineRoomAsync(newRoomName, MpsRoomDefinition.MaximumPlayers, false);
    }

    public async Task FindOnlineRoomsAsync()
    {
        if (roomBusy || IsInRoom)
            return;

        roomBusy = true;
        roomStatus = "방을 찾는 중입니다…";
        try
        {
            roomSearchFailed = false;
            roomList = await GetRoomService().BrowsePublicRoomsAsync();
            roomStatus = roomList.Length == 0 ? "지금 열린 공개방이 없습니다. 방을 만들거나 코드로 참가해 보세요." : string.Empty;
        }
        catch (Exception error)
        {
            roomSearchFailed = true;
            roomList = Array.Empty<MpsRoomDefinition>();
            roomStatus = DescribeRoomError(error);
        }
        finally
        {
            roomBusy = false;
        }
    }

    public async Task LeaveRoomAsync()
    {
        if (roomBusy)
            return;

        bool reloadAfterMatch = matchStarted.Value;
        roomBusy = true;
        roomStatus = "방에서 나가는 중입니다…";
        try
        {
            await ReleaseRoomAsync();
            roomStatus = string.Empty;
            if (reloadAfterMatch)
                ReloadMenuScene();
        }
        catch (Exception error)
        {
            roomStatus = DescribeRoomError(error);
        }
        finally
        {
            roomBusy = false;
        }
    }

    public async Task<bool> RefreshRoomConnection()
    {
        string roomId = activeRoom?.Id;
        if (roomBusy || !CanRetryRoomConnection || string.IsNullOrEmpty(roomId))
            return false;

        await LeaveRoomAsync();
        return await EnterOnlineRoomAsync(() => GetRoomService().JoinRoomAsync(roomId), "다시 연결하는 중입니다…");
    }

    public void ChooseRoomTeam(byte team)
    {
        if (!IsInRoom || IsMatchPlaying || roomBusy || team > 1)
            return;

        if (IsServer)
            AssignTeam(team, LocalRoomClientId);
        else
            RequestJoinTeamRpc(team);
    }

    public void SetRoomAi(int slotIndex, bool enabled)
    {
        if (IsRoomHost && !IsMatchPlaying && !roomBusy && slotIndex >= 0 && slotIndex < slots.Count
            && slots[slotIndex].type != Occupant.Human)
            SvSet(slotIndex, enabled ? Occupant.AI : Occupant.Empty, 0);
    }

    public bool HasOpenSlots
    {
        get
        {
            foreach (TeamSlot slot in RoomSlots)
                if (slot.type == Occupant.Empty)
                    return true;
            return false;
        }
    }

    public void FillRoomWithAi()
    {
        for (int i = 0; i < slots.Count; i++)
            if (slots[i].type == Occupant.Empty)
                SetRoomAi(i, true);
    }

    public void ToggleRoomReady()
    {
        if (OnlineMatchNeedsReady && !IsMatchPlaying && !roomBusy && p2pParticipantClientIds.Contains(LocalRoomClientId))
            ToggleLocalGameReady();
    }

    public async void StartRoomMatch()
    {
        if (!CanStartOnlineMatch)
            return;

        roomBusy = true;
        bool locked = false;
        try
        {
            if (usesMpsRelaySession)
            {
                await GetRoomService().SetLockedAsync(true);
                locked = true;
            }

            SvStartMatch();
            if (!matchStarted.Value && locked)
                await GetRoomService().SetLockedAsync(false);
        }
        catch (Exception error)
        {
            roomStatus = DescribeRoomError(error);
        }
        finally
        {
            roomBusy = false;
        }
    }

    public void StartPractice()
    {
        if (roomBusy || IsInRoom || practiceStarted || GameManager.Instance == null)
            return;
        practiceStarted = true;
        GameManager.Instance.BeginMatch();
    }

    private string GetStartBlockReason()
    {
        bool inRoom = IsInRoom;
        if (!inRoom)
            return LobbyStartGate.GetBlockReason(default);

        int sessionPlayerCount = roomService?.ActiveSession is ISession session
            ? session.PlayerCount
            : LobbyStartInputs.NoSession;
        return LobbyStartGate.GetBlockReason(new LobbyStartInputs(
            inRoom,
            matchStarted.Value,
            ConnectedPlayers,
            usesMpsRelaySession,
            IsServer,
            sessionPlayerCount,
            HasRoomConnectionProblem,
            IsServer ? UnassignedHumanCount() : 0,
            IsGameplayConnectionReady(),
            AreAllParticipantsGameReady()));
    }

    private bool IsGameplayConnectionReady() => p2pConnections?.IsMeshOpen == true
        && p2pParticipantClientIds.Count == ConnectedPlayers && AreAllP2pParticipantsMeshReady();

    private async Task<bool> EnterOnlineRoomAsync(Func<Task<MpsRoomDefinition>> enter, string pendingMessage, bool joiningByCode = false)
    {
        if (roomBusy || IsInRoom || practiceStarted)
            return false;

        roomBusy = true;
        roomStatus = pendingMessage;
        try
        {
            if (!WebRtcIceConfiguration.TryLoadOnline(out _, out string iceError))
                throw new InvalidOperationException(iceError);

            if (roomService?.ActiveSession != null)
                await ReleaseRoomAsync();

            MpsRoomDefinition joined;
            try
            {
                joined = await ConnectToRoomAsync(enter);
            }
            catch (Exception error) when (RelayRoute.TryFallBack(IsRelayConnectionFailure(error)))
            {
                Debug.LogWarning($"[Relay] UDP connection failed, retrying over WebSocket: {error.Message}");
                await ReleaseRoomAsync();
                roomStatus = "다른 방식으로 다시 연결하는 중입니다…";
                joined = await ConnectToRoomAsync(enter);
            }

            activeRoom = joined;
            p2pRoomId = joined.Id;
            StartP2pSignaling();
            hadRoomConnection = true;
            meshPendingSince = Time.realtimeSinceStartupAsDouble;
            roomStatus = string.Empty;
            return true;
        }
        catch (Exception error)
        {
            if (IsRelayConnectionFailure(error))
                RelayRoute.ReportFailure();
            try
            {
                await ReleaseRoomAsync();
            }
            catch (Exception)
            {
                // The active handle remains available for cleanup on the next attempt.
            }
            roomStatus = DescribeRoomError(error, joiningByCode);
            return false;
        }
        finally
        {
            roomBusy = false;
        }
    }

    /// <summary>지금 정해진 Relay 방식으로 방에 한 번 들어가 본다.</summary>
    private async Task<MpsRoomDefinition> ConnectToRoomAsync(Func<Task<MpsRoomDefinition>> enter)
    {
        NetworkManager network = NetworkManager.Singleton;
        if (network == null || network.IsListening || network.ShutdownInProgress
            || !(network.NetworkConfig.NetworkTransport is UnityTransport transport))
            throw new InvalidOperationException("이전 연결을 정리하는 중입니다. 잠시 후 다시 시도해 주세요.");

        NetworkConnectionReporter.Instance?.Clear();
        usesMpsRelaySession = true;
        GetRoomService().UseWebSocketRelay = RelayRoute.UseWebSocket;
        transport.UseWebSockets = RelayRoute.UseWebSocket;
        transport.MaxConnectAttempts = RelayRoute.ConnectAttempts;
        transport.MaxPacketQueueSize = RelayRoutePolicy.PacketQueueSize;

        MpsRoomDefinition joined = await enter();
        roomStatus = "방에 연결하는 중입니다…";
        await WaitForRoomConnectionAsync(network, transport);
        Debug.Log($"[Relay] Connected over {(RelayRoute.UseWebSocket ? "WSS" : "DTLS")}.");
        return joined;
    }

    private static bool IsRelayConnectionFailure(Exception error) => error is TimeoutException
        || error is SessionException { Error: SessionError.NetworkManagerStartFailed };

    private async Task WaitForRoomConnectionAsync(NetworkManager network, UnityTransport transport)
    {
        double deadline = Time.realtimeSinceStartupAsDouble + RoomConnectTimeout;
        while (this != null && network != null && network.IsListening && !network.ShutdownInProgress
               && Time.realtimeSinceStartupAsDouble < deadline)
        {
            // 방장은 Relay에 닿지 않아도 NGO가 시작되므로 Relay 연결까지 확인한다.
            if (IsSpawned && (IsServer ? IsRelayEstablished(transport) : network.IsConnectedClient))
                return;
            await Task.Yield();
        }

        throw new TimeoutException("방에 연결하지 못했습니다. 인터넷 연결을 확인하고 다시 시도해 주세요.");
    }

    private static bool IsRelayEstablished(UnityTransport transport)
    {
        NetworkDriver driver = transport.GetNetworkDriver();
        return driver.IsCreated && driver.GetRelayConnectionStatus() == RelayConnectionStatus.Established;
    }

    private async Task CloseDisconnectedRoomAsync()
    {
        await LeaveRoomAsync();
        if (this != null && string.IsNullOrEmpty(roomStatus))
            roomStatus = "방 연결이 끊겼습니다. 방을 다시 찾거나 코드를 입력해 주세요.";
    }

    private async Task ReleaseRoomAsync()
    {
        // 방 ID를 비우기 전에 직접 연결부터 닫는다. 네트워크 종료 중 접속 해제 콜백이 참가자 목록을 바꿔도
        // 닫힌 메시를 빈 방 ID로 다시 설정하지 않게 한다.
        StopP2pSignaling();
        activeRoom = null;
        roomList = Array.Empty<MpsRoomDefinition>();
        lanMenu = false;
        hadRoomConnection = false;
        p2pRoomId = null;
        try
        {
            if (roomService != null)
                await roomService.LeaveAsync();
        }
        finally
        {
            NetworkManager network = NetworkManager.Singleton;
            if (network != null && network.IsListening && !network.ShutdownInProgress)
                network.Shutdown();
            while (network != null && network.ShutdownInProgress)
                await Task.Yield();
            usesMpsRelaySession = false;
        }
    }

    private MpsSessionRoomService GetRoomService() => roomService ??= new MpsSessionRoomService($"frontend-v4-{Application.version}");

    private static string DescribeRoomError(Exception error, bool joiningByCode = false)
    {
        if (error is ArgumentException || error is InvalidOperationException || error is TimeoutException)
            return error.Message.Split('\n')[0];
        if (error is SessionException sessionError)
        {
            if (sessionError.Error == SessionError.RateLimitExceeded)
                return "요청이 너무 많습니다. 잠시 후 다시 시도해 주세요.";
            if (sessionError.Error == SessionError.SessionNotFound || sessionError.Error == SessionError.SessionDeleted
                || sessionError.Error == SessionError.InvalidSessionIdentifier)
                return "방을 찾을 수 없습니다. 코드를 확인하거나 새 방을 만들어 주세요.";

            string response = sessionError.Message ?? string.Empty;
            if (response.IndexOf("full", StringComparison.OrdinalIgnoreCase) >= 0)
                return "방이 가득 찼습니다.";
            if (response.IndexOf("locked", StringComparison.OrdinalIgnoreCase) >= 0)
                return "이미 경기를 시작한 방입니다.";
        }
        if (joiningByCode)
            return "이 코드로 참가하지 못했습니다. 코드를 확인하거나 방장에게 새 코드를 받아 주세요.";
        return "요청을 처리하지 못했습니다. 인터넷 연결을 확인하고 다시 시도해 주세요.";
    }

    private void OpenLegacyLanMenu()
    {
        lanMenu = true;
        roomStatus = string.Empty;
    }

    private void OnGUI()
    {
        if (lanMenu && !IsInRoom && !hadRoomConnection)
            DrawLanDiagnostics();

        bool interrupted = IsMatchPlaying && ConnectedPlayers > 1 && p2pConnections?.HasFailedPeer == true;
        if ((practiceStarted || IsMatchPlaying) && GameManager.Instance != null
            && (interrupted || GameManager.Instance.IsPaused || GameManager.Instance.State == GameManager.MatchState.GameOver))
        {
            GUILayout.BeginArea(new Rect(24, 24, 285, 120));
            if (interrupted)
                GUILayout.Label("A match connection was lost.");
            if (GUILayout.Button("Return to menu", GUILayout.Height(40)))
            {
                if (practiceStarted) ReloadMenuScene();
                else _ = LeaveRoomAsync();
            }
            GUILayout.EndArea();
        }
    }

    private void DrawLanDiagnostics()
    {
        NetworkManager network = NetworkManager.Singleton;
        if (network == null)
            return;

        GUILayout.BeginArea(new Rect(24, 24, 320, 240), GUI.skin.box);
        GUILayout.Label("LAN diagnostic • direct IP");
        ipAddress = GUILayout.TextField(ipAddress, 64);
        if (GUILayout.Button("Host"))
            StartLan(host: true);
        if (GUILayout.Button("Join"))
            StartLan(host: false);
        GUILayout.Label(roomStatus);
        if (GUILayout.Button("Back"))
        {
            if (network.IsListening)
                network.Shutdown();
            lanMenu = false;
            menu.ShowMain();
        }
        GUILayout.EndArea();
    }

    private void StartLan(bool host)
    {
        NetworkManager network = NetworkManager.Singleton;
        if (network.IsListening || network.ShutdownInProgress || !(network.NetworkConfig.NetworkTransport is UnityTransport transport))
            return;

        usesMpsRelaySession = false;
        transport.UseWebSockets = false;
        transport.MaxPacketQueueSize = UnityTransport.InitialMaxPacketQueueSize;
        transport.MaxConnectAttempts = NetworkParameterConstants.MaxConnectAttempts;
        transport.SetConnectionData(host ? "127.0.0.1" : ipAddress.Trim(), port, "0.0.0.0");
        bool started = host ? network.StartHost() : network.StartClient();
        roomStatus = started ? "Connecting…" : "Could not start the LAN connection.";
    }

    private void ReloadMenuScene()
    {
        Time.timeScale = 1;
        SceneManager.LoadScene(gameObject.scene.path);
    }
}
