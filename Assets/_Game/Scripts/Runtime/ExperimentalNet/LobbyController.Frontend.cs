using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class LobbyController
{
    private const double RoomConnectTimeout = 20;
    private PregameMenu menu;
    private MpsSessionRoomService roomService;
    private MpsRoomDefinition activeRoom;
    private MpsRoomDefinition[] roomList = Array.Empty<MpsRoomDefinition>();
    private string roomStatus = string.Empty;
    private bool roomBusy;
    private bool lanMenu;
    private bool practiceStarted;
    private bool hadRoomConnection;
    private double meshPendingSince;
    private double nextSignalingRegistrationAt;
    private List<TeamSlot> visibleSlots;

    public string RoomTitle => activeRoom?.Name ?? "LAN room";
    public string RoomCode => roomService?.ActiveSession?.Code ?? string.Empty;
    public string RoomStatus => roomStatus;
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
    public bool OnlineMatchNeedsReady => IsInRoom && !P2pPlayerCountPolicy.CanStartWithoutDirectP2p(ConnectedPlayers, usesMpsRelaySession);
    public bool CanStartOnlineMatch => IsRoomHost && !roomBusy && string.IsNullOrEmpty(GetStartBlockReason());
    public bool HasRoomConnectionProblem => IsInRoom && !IsMatchPlaying && OnlineMatchNeedsReady
        && (p2pConnections?.HasFailedPeer == true ||
            (!IsGameplayConnectionReady() && Time.realtimeSinceStartupAsDouble - meshPendingSince >= RoomConnectTimeout));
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
        EnterOnlineRoomAsync(() => GetRoomService().CreateRoomAsync(name, maxPlayers, isPrivate), "Creating room…");

    public Task<bool> JoinOnlineRoomAsync(MpsRoomDefinition room) =>
        EnterOnlineRoomAsync(() => GetRoomService().JoinRoomAsync(room?.Id), "Joining room…");

    public Task<bool> JoinOnlineByCodeAsync(string code) =>
        EnterOnlineRoomAsync(() => GetRoomService().JoinByCodeAsync(code), "Checking room code…", joiningByCode: true);

    public async Task FindOnlineRoomsAsync()
    {
        if (roomBusy || IsInRoom)
            return;

        roomBusy = true;
        roomStatus = "Finding rooms…";
        try
        {
            roomList = await GetRoomService().BrowsePublicRoomsAsync();
            roomStatus = roomList.Length == 0 ? "No public rooms. Create one or join with a code." : string.Empty;
        }
        catch (Exception error)
        {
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
        roomStatus = "Leaving room…";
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
        return await EnterOnlineRoomAsync(() => GetRoomService().JoinRoomAsync(roomId), "Reconnecting…");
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
        if (!IsInRoom || matchStarted.Value)
            return "Waiting for the room connection…";
        if (!P2pPlayerCountPolicy.IsSupported(ConnectedPlayers) || (!usesMpsRelaySession && ConnectedPlayers < 2))
            return "Waiting for another player…";
        if (IsServer && roomService?.ActiveSession is ISession session && session.PlayerCount != ConnectedPlayers)
            return "Waiting for players to finish joining…";
        if (HasRoomConnectionProblem)
        {
            if (!usesMpsRelaySession)
                return "Direct LAN connection failed. Leave and use Online Play to allow relaying.";
            return IsRoomHost ? "Match connection failed. Ask the affected player to rejoin, or create a new room."
                : "Match connection failed. Reconnect to the room and try again.";
        }
        if (IsServer && UnassignedHumanCount() != 0)
            return "Every player needs a team.";
        if (!OnlineMatchNeedsReady)
            return string.Empty;
        if (!IsGameplayConnectionReady())
            return "Connecting players for the match…";
        if (!AreAllParticipantsGameReady())
            return "Waiting for players to ready up…";
        return IsRoomHost ? string.Empty : "Waiting for the host to start…";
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

            NetworkManager network = NetworkManager.Singleton;
            if (network == null || network.IsListening || network.ShutdownInProgress
                || !(network.NetworkConfig.NetworkTransport is UnityTransport transport))
                throw new InvalidOperationException("The network is still shutting down. Try again shortly.");

            NetworkConnectionReporter.Instance?.Clear();
            usesMpsRelaySession = true;
            transport.UseWebSockets = true;
            MpsRoomDefinition joined = await enter();
            roomStatus = "Connecting to the room…";
            await WaitForRoomConnectionAsync(network);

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

    private async Task WaitForRoomConnectionAsync(NetworkManager network)
    {
        double deadline = Time.realtimeSinceStartupAsDouble + RoomConnectTimeout;
        while (this != null && network != null && network.IsListening && !network.ShutdownInProgress
               && Time.realtimeSinceStartupAsDouble < deadline)
        {
            if (IsSpawned && (IsServer || network.IsConnectedClient))
                return;
            await Task.Yield();
        }

        throw new TimeoutException("Could not connect to the room. Check your internet connection and try again.");
    }

    private async Task CloseDisconnectedRoomAsync()
    {
        await LeaveRoomAsync();
        if (this != null && string.IsNullOrEmpty(roomStatus))
            roomStatus = "The room connection ended. Find a room or try the code again.";
    }

    private async Task ReleaseRoomAsync()
    {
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

    private MpsSessionRoomService GetRoomService() => roomService ??= new MpsSessionRoomService($"frontend-v2-{Application.version}");

    private static string DescribeRoomError(Exception error, bool joiningByCode = false)
    {
        if (error is ArgumentException || error is InvalidOperationException || error is TimeoutException)
            return error.Message.Split('\n')[0];
        if (error is SessionException sessionError)
        {
            if (sessionError.Error == SessionError.RateLimitExceeded)
                return "Too many requests. Wait a moment and try again.";
            if (sessionError.Error == SessionError.SessionNotFound || sessionError.Error == SessionError.SessionDeleted
                || sessionError.Error == SessionError.InvalidSessionIdentifier)
                return "Room not found. Check the code or create a new room.";

            string response = sessionError.Message ?? string.Empty;
            if (response.IndexOf("full", StringComparison.OrdinalIgnoreCase) >= 0)
                return "This room is full.";
            if (response.IndexOf("locked", StringComparison.OrdinalIgnoreCase) >= 0)
                return "This room is already starting a match.";
        }
        if (joiningByCode)
            return "Could not join with that code. Check the code or ask the host for a new one.";
        return "Could not complete the room request. Check your connection and try again.";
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
