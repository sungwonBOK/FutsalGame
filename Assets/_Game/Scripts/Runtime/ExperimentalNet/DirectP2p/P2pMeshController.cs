using System;
using System.Collections.Generic;
using Unity.WebRTC;
using UnityEngine;

public static class P2pMeshRequirements
{
    public static int RequiredPeerCount(ulong localPeerId, IReadOnlyCollection<ulong> participants)
    {
        return RequiredPeers(localPeerId, participants).Count;
    }

    public static bool IsOpen(ulong localPeerId, IReadOnlyCollection<ulong> participants, IReadOnlyCollection<ulong> openPeerIds)
    {
        HashSet<ulong> required = RequiredPeers(localPeerId, participants);
        if (required.Count == 0)
            return true;
        if (openPeerIds == null)
            return false;

        foreach (ulong peerId in required)
        {
            if (!Contains(openPeerIds, peerId))
                return false;
        }

        return true;
    }

    public static HashSet<ulong> RequiredPeers(ulong localPeerId, IReadOnlyCollection<ulong> participants)
    {
        HashSet<ulong> peers = new HashSet<ulong>();
        if (participants == null)
            return peers;

        foreach (ulong participant in participants)
        {
            if (participant != localPeerId)
                peers.Add(participant);
        }

        return peers;
    }

    private static bool Contains(IReadOnlyCollection<ulong> ids, ulong value)
    {
        foreach (ulong id in ids)
        {
            if (id == value)
                return true;
        }

        return false;
    }
}

/// <summary>
/// 참가자마다 경기 데이터를 주고받을 경로를 유지한다. 직접 연결을 먼저 시도하고,
/// 실패하거나 경기 중 끊기면 그 상대만 중계 경로(방장)로 바꾼다. 나머지 직접 연결은 그대로 둔다.
/// 중계로 주고받는 동안에도 직접 연결을 몇 번 더 시도하고(<see cref="P2pReconnectSchedule"/>), 열리면 되돌아간다.
/// </summary>
[DisallowMultipleComponent]
public sealed class P2pMeshController : MonoBehaviour
{
    private readonly Dictionary<ulong, P2pConnectionAttempt> attempts = new Dictionary<ulong, P2pConnectionAttempt>();
    private readonly HashSet<ulong> failedPeerCreations = new HashSet<ulong>();
    // 직접 연결이 한 번이라도 실패한 상대. 다시 열리기 전까지 중계 경로를 쓴다.
    private readonly HashSet<ulong> directLost = new HashSet<ulong>();
    private readonly Dictionary<ulong, ushort> attemptNumbers = new Dictionary<ulong, ushort>();
    private readonly P2pReconnectSchedule reconnects = new P2pReconnectSchedule();
    private readonly List<ulong> dueReconnects = new List<ulong>();
    private readonly P2pSignalInbox inbox = new P2pSignalInbox();
    private Func<ulong, IRealtimePeerConnection> peerConnectionFactory;
    private IPeerGameplayRelay gameplayRelay;
    private RTCConfiguration iceConfiguration = WebRtcIceConfiguration.Lan;
    private bool isLan = true;
    private string roomId;
    private ulong localPeerId;
    private HashSet<ulong> participants = new HashSet<ulong>();
    private bool configured;

    /// <summary>모든 참가자와 직접 또는 중계로 데이터를 주고받을 수 있는지.</summary>
    public bool IsMeshOpen { get; private set; }
    public bool HasRemotePeers => attempts.Count + failedPeerCreations.Count > 0;
    /// <summary>직접 연결에 실패했고 대신할 중계 경로도 없는 상대가 있는지.</summary>
    public bool HasFailedPeer { get; private set; }
    /// <summary>중계 경로를 쓰는 상대가 있는지.</summary>
    public bool HasRelayedPeer { get; private set; }
    public event Action<ulong, P2pAttemptState, P2pDiagnosticEvent> PeerStateChanged;
    public event Action<DirectP2pSignal> SignalProduced;
    public event Action<ulong, byte[]> GameplayPayloadReceived;

    public void SetIceConfiguration(RTCConfiguration configuration, bool lan)
    {
        if (configured)
            throw new InvalidOperationException("Set the ICE configuration before configuring the mesh.");

        iceConfiguration = configuration;
        isLan = lan;
    }

    /// <summary>직접 연결이 안 되는 상대에게 쓸 중계 경로. 없으면 직접 연결만 쓴다.</summary>
    public void SetGameplayRelay(IPeerGameplayRelay relay)
    {
        if (configured)
            throw new InvalidOperationException("Set the gameplay relay before configuring the mesh.");

        if (gameplayRelay != null)
            gameplayRelay.PayloadReceived -= HandleRelayedPayload;
        gameplayRelay = relay;
        if (gameplayRelay != null)
            gameplayRelay.PayloadReceived += HandleRelayedPayload;
    }

    public void SetPeerConnectionFactory(Func<ulong, IRealtimePeerConnection> factory)
    {
        if (configured)
            throw new InvalidOperationException("Set the peer connection factory before configuring the mesh.");

        peerConnectionFactory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    public void Configure(string roomId, ulong localPeerId, IReadOnlyCollection<ulong> participants)
    {
        if (string.IsNullOrWhiteSpace(roomId))
            throw new ArgumentException("A room ID is required.", nameof(roomId));
        if (participants == null)
            throw new ArgumentNullException(nameof(participants));

        if (!configured || this.roomId != roomId || this.localPeerId != localPeerId)
            ShutdownAttempts("session changed");
        this.roomId = roomId;
        this.localPeerId = localPeerId;
        this.participants = new HashSet<ulong>(participants);
        this.participants.Add(localPeerId);
        configured = true;

        failedPeerCreations.RemoveWhere(id => !this.participants.Contains(id));
        foreach (ulong peerId in new List<ulong>(attempts.Keys))
        {
            if (this.participants.Contains(peerId))
                continue;

            P2pConnectionAttempt removed = attempts[peerId];
            attempts.Remove(peerId);
            removed.Stop("peer left");
            directLost.Remove(peerId);
            attemptNumbers.Remove(peerId);
            reconnects.Forget(peerId);
        }

        foreach (ulong peerId in this.participants)
        {
            if (peerId != localPeerId && !attempts.ContainsKey(peerId) && !failedPeerCreations.Contains(peerId))
                CreateAttempt(peerId, Time.realtimeSinceStartup);
        }

        RefreshMeshState();
    }

    public bool ReceiveSignal(DirectP2pSignal signal)
    {
        if (!configured || !signal.IsValid || signal.RecipientId != localPeerId || signal.Session.RoomId != roomId)
            return false;

        ulong senderId = signal.SenderId;
        bool startsNewerAttempt = !LeadsReconnect(senderId) && signal.Session.Attempt > AttemptNumberOf(senderId);
        if (attempts.TryGetValue(senderId, out P2pConnectionAttempt attempt))
        {
            if (startsNewerAttempt)
                attempt = ReplaceAttempt(senderId, signal.Session.Attempt, Time.realtimeSinceStartup);
            return attempt != null && attempt.Receive(signal, Time.realtimeSinceStartup);
        }

        // The Relay message can arrive before the replicated participant list adds its sender.
        if (failedPeerCreations.Contains(senderId) || !inbox.TryStore(signal, out _))
            return false;
        if (startsNewerAttempt)
            attemptNumbers[senderId] = signal.Session.Attempt;
        return true;
    }

    public bool TryGetOpenLink(ulong peerId, out IRealtimeDataChannel channel)
    {
        channel = null;
        if (!attempts.TryGetValue(peerId, out P2pConnectionAttempt attempt) || attempt.State != P2pAttemptState.Open)
            return false;

        channel = attempt.GameplayChannel;
        return channel != null;
    }

    public bool TryBroadcastGameplay(byte[] payload)
    {
        if (!IsMeshOpen || payload == null)
            return false;

        bool sentToAll = true;
        foreach (ulong peerId in participants)
            if (peerId != localPeerId)
                sentToAll &= TrySendGameplayTo(peerId, payload);

        return sentToAll;
    }

    public bool TrySendGameplayTo(ulong peerId, byte[] payload)
    {
        if (payload == null)
            return false;
        if (TryGetOpenLink(peerId, out IRealtimeDataChannel channel))
        {
            channel.Send(payload);
            return true;
        }

        return UsesRelay(peerId) && gameplayRelay.TrySend(peerId, payload);
    }

    /// <summary>이 상대와 지금 데이터를 주고받을 수 있는지(직접 또는 중계).</summary>
    public bool IsPeerReachable(ulong peerId) => TryGetOpenLink(peerId, out _) || UsesRelay(peerId);

    public void Shutdown(string reason)
    {
        ShutdownAttempts(reason);
        configured = false;
        SetGameplayRelay(null);
        IsMeshOpen = false;
        HasFailedPeer = false;
        HasRelayedPeer = false;
    }

    private void Update()
    {
        Tick(Time.realtimeSinceStartup);
    }

    /// <summary>연결 시간 초과를 확인하고, 때가 된 상대에게 직접 연결을 다시 시도한다.</summary>
    public void Tick(float nowSeconds)
    {
        if (!configured)
            return;

        foreach (P2pConnectionAttempt attempt in attempts.Values)
            attempt.Tick(nowSeconds);

        reconnects.TakeDue(nowSeconds, dueReconnects);
        foreach (ulong peerId in dueReconnects)
            if (attempts.ContainsKey(peerId))
                ReplaceAttempt(peerId, (ushort)(AttemptNumberOf(peerId) + 1), nowSeconds);
    }

    // 두 사람이 동시에 다시 시도하면 서로의 시도를 지우므로, 처음 연결을 제안한 쪽(번호가 작은 쪽)만 다시 시작한다.
    private bool LeadsReconnect(ulong peerId) => localPeerId < peerId;

    private ushort AttemptNumberOf(ulong peerId) => attemptNumbers.TryGetValue(peerId, out ushort number) ? number : (ushort)0;

    private P2pConnectionAttempt ReplaceAttempt(ulong peerId, ushort attemptNumber, float nowSeconds)
    {
        directLost.Add(peerId);
        P2pConnectionAttempt previous = attempts[peerId];
        attempts.Remove(peerId);
        previous.Stop("a newer attempt started");
        attemptNumbers[peerId] = attemptNumber;
        CreateAttempt(peerId, nowSeconds);
        RefreshMeshState();
        return attempts.TryGetValue(peerId, out P2pConnectionAttempt attempt) ? attempt : null;
    }

    private void CreateAttempt(ulong peerId, float nowSeconds)
    {
        if (!P2pSessionKey.TryCreate(roomId, localPeerId, peerId, out P2pSessionKey session, out _, AttemptNumberOf(peerId)))
            return;

        IRealtimePeerConnection connection;
        try
        {
            connection = peerConnectionFactory != null
                ? peerConnectionFactory(peerId)
                : new UnityWebRtcPeerConnection(this, iceConfiguration, isLan);
        }
        catch (ArgumentException)
        {
            failedPeerCreations.Add(peerId);
            RefreshMeshState();
            PeerStateChanged?.Invoke(peerId, P2pAttemptState.Failed, new P2pDiagnosticEvent(
                session, peerId, localPeerId == session.LowerPeerId, "failed", "creating WebRTC connection", "ICE configuration rejected"));
            return;
        }

        UnityWebRtcPeerConnection webRtc = connection as UnityWebRtcPeerConnection;
        if (webRtc != null)
            webRtc.IceDiagnostic += message => Debug.Log($"[P2P] local={localPeerId} peer={peerId} {message}", this);

        P2pConnectionAttempt attempt = new P2pConnectionAttempt(session, localPeerId, connection, inbox);
        attempt.SignalProduced += SignalProduced;
        attempt.GameplayMessageReceived += payload => GameplayPayloadReceived?.Invoke(peerId, payload);
        attempt.StateChanged += (state, diagnostic) =>
        {
            if (state == P2pAttemptState.Open)
            {
                webRtc?.StartIceDiagnostics();
                reconnects.Opened(peerId, wasRelayed: directLost.Remove(peerId), Time.realtimeSinceStartup);
            }
            else if (state == P2pAttemptState.Failed)
            {
                Debug.Log($"[P2P] local={localPeerId} peer={peerId} attempt={attempt.AttemptNumber} candidates {attempt.CandidateSummary}", this);
                directLost.Add(peerId);
                if (LeadsReconnect(peerId))
                    reconnects.Failed(peerId, Time.realtimeSinceStartup);
            }

            RefreshMeshState();
            PeerStateChanged?.Invoke(peerId, state, diagnostic);
        };
        attempts.Add(peerId, attempt);
        attempt.Start(nowSeconds);
    }

    private void RefreshMeshState()
    {
        bool hasFailedPeer = false;
        bool hasRelayedPeer = false;
        List<ulong> reachablePeers = new List<ulong>();
        foreach (ulong peerId in participants)
        {
            if (peerId == localPeerId)
                continue;

            if (IsPeerReachable(peerId))
                reachablePeers.Add(peerId);
            if (UsesRelay(peerId))
                hasRelayedPeer = true;
            else if (HasDirectFailed(peerId))
                hasFailedPeer = true;
        }

        HasFailedPeer = hasFailedPeer;
        HasRelayedPeer = hasRelayedPeer;
        IsMeshOpen = P2pMeshRequirements.IsOpen(localPeerId, participants, reachablePeers);
    }

    private bool HasDirectFailed(ulong peerId) => failedPeerCreations.Contains(peerId) || directLost.Contains(peerId);

    private bool UsesRelay(ulong peerId) => gameplayRelay != null && HasDirectFailed(peerId);

    private void HandleRelayedPayload(ulong senderId, byte[] payload)
    {
        if (!configured || senderId == localPeerId || !participants.Contains(senderId))
            return;

        // 상대는 직접 연결이 실패했을 때만 중계로 보낸다. 이쪽이 아직 모르면 답장이 끊긴 채널로 가므로 같이 바꾼다.
        // 다시 연결하는 중이거나 방금 다시 열렸을 때 오는 것은 전환 전에 보낸 데이터라 새 연결을 끝내지 않는다.
        if (attempts.TryGetValue(senderId, out P2pConnectionAttempt attempt) && !directLost.Contains(senderId)
            && !reconnects.IsSwitchingBack(senderId, Time.realtimeSinceStartup))
            attempt.Abandon("the peer switched to the relay");
        GameplayPayloadReceived?.Invoke(senderId, payload);
    }

    private void ShutdownAttempts(string reason)
    {
        foreach (P2pConnectionAttempt attempt in attempts.Values)
            attempt.Stop(reason);
        attempts.Clear();
        failedPeerCreations.Clear();
        directLost.Clear();
        attemptNumbers.Clear();
        reconnects.Clear();
    }

    private void OnDestroy()
    {
        Shutdown("destroyed");
    }
}
