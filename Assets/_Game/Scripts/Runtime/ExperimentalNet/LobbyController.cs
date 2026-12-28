using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using Unity.WebRTC;
using UnityEngine;

public enum Occupant : byte { Empty, Human, AI }

public struct TeamSlot : INetworkSerializeByMemcpy, IEquatable<TeamSlot>
{
    public byte team;       // 0 = Blue, 1 = Red
    public Occupant type;   // 빈칸 / 사람 / AI
    public ulong clientId;  // type==Human일 때 배치된 클라이언트 id

    public bool Equals(TeamSlot o) => team == o.team && type == o.type && clientId == o.clientId;
    public override bool Equals(object o) => o is TeamSlot s && Equals(s);
    public override int GetHashCode() => (team, (byte)type, clientId).GetHashCode();
}

/// <summary>접속한 사람의 표시 이름.</summary>
public struct PlayerNameEntry : INetworkSerializeByMemcpy, IEquatable<PlayerNameEntry>
{
    public ulong clientId;
    public FixedString64Bytes name;

    public bool Equals(PlayerNameEntry o) => clientId == o.clientId && name.Equals(o.name);
    public override bool Equals(object o) => o is PlayerNameEntry e && Equals(e);
    public override int GetHashCode() => (clientId, name).GetHashCode();
}

/// <summary>Owns the synchronized teams, readiness and match start for the scene.</summary>
public partial class LobbyController : NetworkBehaviour
{
    [Header("접속")]
    [SerializeField] private string ipAddress = "127.0.0.1";
    [SerializeField] private ushort port = 7777;

    [Header("로비 기본값")]
    [Tooltip("호스트 시작 시 팀당 기본 슬롯 수.")]
    [SerializeField] private int defaultSlotsPerTeam = 3;

    // 동기화되는 슬롯 목록(호스트가 편집).
    private readonly NetworkList<TeamSlot> slots = new NetworkList<TeamSlot>();
    private readonly NetworkList<ulong> p2pParticipantClientIds = new NetworkList<ulong>();
    private readonly NetworkList<ulong> p2pMeshReadyClientIds = new NetworkList<ulong>();
    private readonly NetworkList<ulong> gameReadyClientIds = new NetworkList<ulong>();
    private readonly NetworkList<PlayerNameEntry> playerNames = new NetworkList<PlayerNameEntry>();
    private readonly NetworkVariable<bool> matchStarted = new NetworkVariable<bool>(false);
    private readonly NetworkVariable<FixedString128Bytes> lanRoomId = new NetworkVariable<FixedString128Bytes>();
    private readonly HashSet<ulong> signalingReadyClients = new HashSet<ulong>();
    private bool usesMpsRelaySession;
    private NgoPeerSignalTransport p2pSignalRelay;
    private NgoGameplayRelay p2pGameplayRelay;
    private P2pMeshController p2pConnections;
    private P2pGameplayTransport p2pGameplayTransport;
    private string p2pRoomId;

    // ---------------- 네트워크 수명주기 ----------------

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            slots.Clear();
            p2pParticipantClientIds.Clear();
            p2pMeshReadyClientIds.Clear();
            gameReadyClientIds.Clear();
            playerNames.Clear();
            matchStarted.Value = false;
            for (byte t = 0; t < 2; t++)
                for (int i = 0; i < Mathf.Max(defaultSlotsPerTeam, MpsRoomDefinition.MaximumPlayers / 2); i++)
                    slots.Add(new TeamSlot { team = t, type = Occupant.Empty, clientId = 0 });
            NetworkManager.OnClientDisconnectCallback += HandleClientDisconnect;
            NetworkManager.OnClientConnectedCallback += HandleP2pClientConnected;
            signalingReadyClients.Clear();
            if (!usesMpsRelaySession)
                lanRoomId.Value = new FixedString128Bytes(Guid.NewGuid().ToString("N"));
        }

        matchStarted.OnValueChanged += HandleMatchStartedChanged;
        p2pParticipantClientIds.OnListChanged += HandleP2pParticipantsChanged;
        slots.OnListChanged += HandleSlotsChanged;
        visibleSlots = null;
        if (!usesMpsRelaySession)
            p2pRoomId = lanRoomId.Value.ToString();
        StartP2pSignaling();

        // 경기가 이미 시작된 뒤에 들어온 사람은 값이 바뀌는 순간을 놓친다.
        // 그대로 두면 그 사람 화면에만 오프라인 캐릭터가 남아 경기에 섞인다.
        if (matchStarted.Value && !IsServer)
            EnterStartedMatch();

        SubmitLocalNickname();
    }

    public override void OnNetworkDespawn()
    {
        if (NetworkManager != null)
        {
            NetworkManager.OnClientDisconnectCallback -= HandleClientDisconnect;
            NetworkManager.OnClientConnectedCallback -= HandleP2pClientConnected;
        }

        matchStarted.OnValueChanged -= HandleMatchStartedChanged;
        p2pParticipantClientIds.OnListChanged -= HandleP2pParticipantsChanged;
        slots.OnListChanged -= HandleSlotsChanged;
        visibleSlots = null;
        StopP2pSignaling();
        p2pRoomId = null;
        signalingReadyClients.Clear();
    }

    private void HandleSlotsChanged(NetworkListEvent<TeamSlot> changeEvent) => visibleSlots = null;

    private void StartP2pSignaling()
    {
        if (p2pConnections != null || p2pSignalRelay != null)
            return;
        if (string.IsNullOrWhiteSpace(p2pRoomId))
        {
            return;
        }

        bool useLanIce = !usesMpsRelaySession;
        RTCConfiguration iceConfiguration = WebRtcIceConfiguration.Lan;
        if (!useLanIce && !WebRtcIceConfiguration.TryLoadOnline(out iceConfiguration, out string error))
        {
            roomStatus = error;
            return;
        }

        p2pSignalRelay = new NgoPeerSignalTransport(NetworkManager);
        p2pSignalRelay.SignalReceived += HandleP2pSignal;
        p2pSignalRelay.Start();

        p2pGameplayRelay = new NgoGameplayRelay(NetworkManager);
        p2pGameplayRelay.Start();

        p2pConnections = gameObject.AddComponent<P2pMeshController>();
        p2pConnections.SetGameplayRelay(p2pGameplayRelay);
        p2pConnections.SetIceConfiguration(iceConfiguration, useLanIce);
        p2pConnections.SignalProduced += SendP2pSignal;
        p2pConnections.PeerStateChanged += HandleP2pStateChanged;
        p2pGameplayTransport = gameObject.AddComponent<P2pGameplayTransport>();
        p2pGameplayTransport.Configure(p2pConnections);

        if (IsServer)
        {
            signalingReadyClients.Add(NetworkManager.LocalClientId);
            RefreshP2pParticipants();
        }

        ConfigureP2pPeers();
        nextSignalingRegistrationAt = 0;
    }

    private void StopP2pSignaling()
    {
        if (p2pSignalRelay != null)
        {
            p2pSignalRelay.SignalReceived -= HandleP2pSignal;
            p2pSignalRelay.Stop();
            p2pSignalRelay = null;
        }

        if (p2pConnections != null)
        {
            p2pConnections.SignalProduced -= SendP2pSignal;
            p2pConnections.PeerStateChanged -= HandleP2pStateChanged;
            p2pConnections.Shutdown("lobby stopped");
            Destroy(p2pConnections);
            p2pConnections = null;
        }

        p2pGameplayRelay?.Stop();
        p2pGameplayRelay = null;

        if (p2pGameplayTransport != null)
        {
            Destroy(p2pGameplayTransport);
            p2pGameplayTransport = null;
        }
    }

    private void HandleP2pClientConnected(ulong clientId)
    {
        if (clientId != NetworkManager.LocalClientId)
            ClearGameReady();
        RefreshP2pParticipants();
    }

    [Rpc(SendTo.Server)]
    private void RegisterSignalingRpc(string roomId, RpcParams rpcParams = default)
    {
        ulong sender = rpcParams.Receive.SenderClientId;
        if (!IsServer || matchStarted.Value || string.IsNullOrEmpty(p2pRoomId) || roomId != p2pRoomId
            || !NetworkManager.ConnectedClients.ContainsKey(sender) || !signalingReadyClients.Add(sender))
            return;

        RefreshP2pParticipants();
    }

    private void HandleP2pParticipantsChanged(NetworkListEvent<ulong> changeEvent)
    {
        ConfigureP2pPeers();
    }

    private void ConfigureP2pPeers()
    {
        // 방을 나가는 중(방 ID를 비웠거나 네트워크가 꺼지는 중)에는 참가자 목록이 바뀌어도 메시를 건드리지 않는다.
        if (NetworkManager == null || !P2pParticipantRoster.CanConfigureMesh(
                p2pConnections != null, p2pRoomId, NetworkManager.IsListening, NetworkManager.ShutdownInProgress))
            return;

        p2pConnections.Configure(p2pRoomId, NetworkManager.LocalClientId, SnapshotClientIds(p2pParticipantClientIds));
        UpdateP2pSessionStatus();
    }

    private readonly List<ulong> rosterRemovals = new List<ulong>();
    private readonly List<ulong> rosterAdditions = new List<ulong>();

    private void RefreshP2pParticipants()
    {
        if (!IsServer || NetworkManager == null)
            return;

        P2pParticipantRoster.Plan(
            SnapshotClientIds(p2pParticipantClientIds), SortedConnectedClients(), signalingReadyClients,
            rosterRemovals, rosterAdditions);
        foreach (ulong clientId in rosterRemovals)
            p2pParticipantClientIds.Remove(clientId);
        foreach (ulong clientId in rosterAdditions)
            p2pParticipantClientIds.Add(clientId);

        List<ulong> participants = SnapshotClientIds(p2pParticipantClientIds);
        RemoveFlagsOutside(p2pMeshReadyClientIds, participants);
        RemoveFlagsOutside(gameReadyClientIds, participants);
    }

    private void RemoveFlagsOutside(NetworkList<ulong> flags, List<ulong> participants)
    {
        P2pParticipantRoster.RetainOnly(SnapshotClientIds(flags), participants, rosterRemovals);
        foreach (ulong clientId in rosterRemovals)
            flags.Remove(clientId);
    }

    [Rpc(SendTo.Server)]
    private void ReportP2pMeshReadinessRpc(string roomId, bool isReady, RpcParams rpcParams = default)
    {
        if (!IsServer || !P2pMatchStartGate.CanAcceptReadinessReport(
                p2pRoomId,
                roomId,
                rpcParams.Receive.SenderClientId,
                SnapshotClientIds(p2pParticipantClientIds)))
            return;

        SetP2pMeshReady(rpcParams.Receive.SenderClientId, isReady);
    }

    private void SetP2pMeshReady(ulong clientId, bool isReady)
    {
        int index = p2pMeshReadyClientIds.IndexOf(clientId);
        if (isReady && index < 0)
            p2pMeshReadyClientIds.Add(clientId);
        else if (!isReady && index >= 0)
            p2pMeshReadyClientIds.RemoveAt(index);
    }

    private bool AreAllP2pParticipantsMeshReady() =>
        P2pParticipantRoster.AllFlagged(SnapshotClientIds(p2pParticipantClientIds), SnapshotClientIds(p2pMeshReadyClientIds));

    [Rpc(SendTo.Server)]
    private void SetGameReadyRpc(bool isReady, RpcParams rpcParams = default)
    {
        if (!IsServer || matchStarted.Value || !p2pParticipantClientIds.Contains(rpcParams.Receive.SenderClientId))
            return;

        SetGameReady(rpcParams.Receive.SenderClientId, isReady);
    }

    private void ToggleLocalGameReady()
    {
        ulong localClientId = NetworkManager.LocalClientId;
        bool willBeReady = !gameReadyClientIds.Contains(localClientId);
        if (IsServer)
            SetGameReady(localClientId, willBeReady);
        else
            SetGameReadyRpc(willBeReady);
    }

    private void SetGameReady(ulong clientId, bool isReady)
    {
        int index = gameReadyClientIds.IndexOf(clientId);
        if (isReady && index < 0)
            gameReadyClientIds.Add(clientId);
        else if (!isReady && index >= 0)
            gameReadyClientIds.RemoveAt(index);
    }

    private bool AreAllParticipantsGameReady() =>
        P2pParticipantRoster.AllFlagged(SnapshotClientIds(p2pParticipantClientIds), SnapshotClientIds(gameReadyClientIds));

    private void ClearGameReady()
    {
        if (IsServer)
            gameReadyClientIds.Clear();
    }

    private void HandleP2pSignal(DirectP2pSignal signal)
    {
        p2pConnections?.ReceiveSignal(signal);
    }

    private void SendP2pSignal(DirectP2pSignal signal)
    {
        if (p2pSignalRelay != null && !p2pSignalRelay.TrySend(signal, out string error))
            Debug.LogWarning("[P2P] Could not send setup signal: " + error, this);
    }

    private void HandleP2pStateChanged(ulong peerClientId, P2pAttemptState state, P2pDiagnosticEvent message)
    {
        if (state == P2pAttemptState.Failed)
            Debug.Log($"[P2P] Direct connection to {peerClientId} failed: {message.Operation}, {message.Reason}; relayed={p2pConnections.IsPeerReachable(peerClientId)}", this);

        // 방장 경유로 바뀐 상대는 여전히 준비된 상태다. 먼저 보고한 준비 표시를 지우면 다시 켜지지 않는다.
        if (IsServer && (state == P2pAttemptState.Failed || state == P2pAttemptState.Closed)
            && !p2pConnections.IsPeerReachable(peerClientId))
            SetP2pMeshReady(peerClientId, false);

        UpdateP2pSessionStatus();
    }

    private void UpdateP2pSessionStatus()
    {
        bool isLocallyMeshReady = p2pConnections != null && p2pConnections.IsMeshOpen;
        if (!IsSpawned || !NetworkManager.IsListening || NetworkManager.ShutdownInProgress)
            return;
        if (IsServer)
            SetP2pMeshReady(NetworkManager.LocalClientId, isLocallyMeshReady);
        else if (NetworkManager.IsConnectedClient)
            ReportP2pMeshReadinessRpc(p2pRoomId, isLocallyMeshReady);

    }

    /// <summary>
    /// 호스트가 경기를 시작하면 클라이언트도 경기 화면으로 넘어간다.
    /// 경기 흐름(카운트다운·점수·시간)은 서버가 굴려서 복제하므로, 여기서는
    /// 씬에 고정된 오프라인 캐릭터만 치우면 된다.
    /// </summary>
    private void HandleMatchStartedChanged(bool previous, bool current)
    {
        if (!current || IsServer) return; // 서버는 SvStartMatch에서 이미 처리했다

        EnterStartedMatch();
    }

    private void EnterStartedMatch()
    {
        if (MatchSpawner.Instance != null)
            MatchSpawner.Instance.PrepareForNetworkMatch();
    }

    private void HandleClientDisconnect(ulong clientId)
    {
        if (!IsServer) return;

        // 나간 사람이 배치된 칸을 빈칸으로.
        for (int i = 0; i < slots.Count; i++)
        {
            TeamSlot s = slots[i];
            if (s.type == Occupant.Human && s.clientId == clientId)
            {
                s.type = Occupant.Empty; s.clientId = 0;
                slots[i] = s;
            }
        }

        RemovePlayerName(clientId);
        SetP2pMeshReady(clientId, false);
        signalingReadyClients.Remove(clientId);
        ClearGameReady();
        RefreshP2pParticipants();
    }

    // ---------------- 서버(호스트) 슬롯 편집 ----------------

    private void SvSet(int index, Occupant type, ulong clientId)
    {
        if (!IsServer || index < 0 || index >= slots.Count) return;
        TeamSlot s = slots[index];
        s.type = type; s.clientId = clientId;
        slots[index] = s;
        ClearGameReady();
    }

    [Rpc(SendTo.Server)]
    private void RequestJoinTeamRpc(byte team, RpcParams rpcParams = default)
    {
        if (!IsServer || matchStarted.Value || team > 1) return;
        AssignTeam(team, rpcParams.Receive.SenderClientId);
    }

    private void AssignTeam(byte team, ulong joiningClientId)
    {
        for (int i = 0; i < slots.Count; i++)
            if (slots[i].team == team && slots[i].type == Occupant.Human && slots[i].clientId == joiningClientId)
                return;

        int targetSlotIndex = LobbyTeamJoinPolicy.FindFirstEmptySlot(SnapshotSlots(), team);
        if (targetSlotIndex < 0) return;

        VacateHuman(joiningClientId);
        SvSet(targetSlotIndex, Occupant.Human, joiningClientId);
    }

    /// <summary>접속자 목록을 항상 같은 순서로 돌기 위해 정렬해서 돌려준다.</summary>
    private List<ulong> SortedConnectedClients()
    {
        List<ulong> ids = new List<ulong>();
        foreach (ulong id in NetworkManager.ConnectedClientsIds)
            ids.Add(id);

        ids.Sort();
        return ids;
    }

    private void VacateHuman(ulong clientId)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            TeamSlot s = slots[i];
            if (s.type == Occupant.Human && s.clientId == clientId)
            {
                s.type = Occupant.Empty;
                s.clientId = 0;
                slots[i] = s;
            }
        }
    }

    private void SvStartMatch()
    {
        if (!IsServer || !string.IsNullOrEmpty(GetStartBlockReason()))
            return;

        matchStarted.Value = true;

        // 슬롯 구성대로 선수를 네트워크 스폰한 뒤 경기를 연다.
        // 스폰이 먼저여야 킥오프 리셋이 스폰된 선수까지 포함한다.
        if (MatchSpawner.Instance != null)
            MatchSpawner.Instance.ServerSpawnTeams(SnapshotSlots());
        else
            Debug.LogWarning("[LobbyController] 씬에 MatchSpawner가 없어 선수를 스폰하지 못했습니다.", this);

        if (GameManager.Instance != null) GameManager.Instance.BeginMatch();
    }

    /// <summary>NetworkList를 스폰 로직에 넘기기 위해 일반 리스트로 복사한다.</summary>
    private List<TeamSlot> SnapshotSlots()
    {
        List<TeamSlot> copy = new List<TeamSlot>(slots.Count);
        for (int i = 0; i < slots.Count; i++)
            copy.Add(slots[i]);
        return copy;
    }

    private static List<ulong> SnapshotClientIds(NetworkList<ulong> source)
    {
        List<ulong> copy = new List<ulong>(source.Count);
        for (int i = 0; i < source.Count; i++)
            copy.Add(source[i]);
        return copy;
    }

    private int UnassignedHumanCount()
    {
        int n = 0;
        foreach (ulong id in NetworkManager.ConnectedClientsIds)
        {
            bool placed = false;
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].type == Occupant.Human && slots[i].clientId == id) { placed = true; break; }
            if (!placed) n++;
        }
        return n;
    }
}
