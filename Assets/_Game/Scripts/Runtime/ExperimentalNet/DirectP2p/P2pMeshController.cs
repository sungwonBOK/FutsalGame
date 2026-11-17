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

[DisallowMultipleComponent]
public sealed class P2pMeshController : MonoBehaviour
{
    private readonly Dictionary<ulong, P2pConnectionAttempt> attempts = new Dictionary<ulong, P2pConnectionAttempt>();
    private readonly HashSet<ulong> failedPeerCreations = new HashSet<ulong>();
    private readonly P2pSignalInbox inbox = new P2pSignalInbox();
    private Func<ulong, IRealtimePeerConnection> peerConnectionFactory;
    private RTCConfiguration iceConfiguration = WebRtcIceConfiguration.Lan;
    private bool isLan = true;
    private string roomId;
    private ulong localPeerId;
    private HashSet<ulong> participants = new HashSet<ulong>();
    private bool configured;

    public bool IsMeshOpen { get; private set; }
    public bool HasRemotePeers => attempts.Count > 0;
    public bool HasFailedPeer { get; private set; }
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
        }

        foreach (ulong peerId in this.participants)
        {
            if (peerId != localPeerId && !attempts.ContainsKey(peerId) && !failedPeerCreations.Contains(peerId))
                CreateAttempt(peerId);
        }

        RefreshMeshState();
    }

    public bool ReceiveSignal(DirectP2pSignal signal)
    {
        if (!configured || !signal.IsValid || signal.RecipientId != localPeerId || signal.Session.RoomId != roomId)
            return false;

        if (attempts.TryGetValue(signal.SenderId, out P2pConnectionAttempt attempt))
            return attempt.Receive(signal, Time.realtimeSinceStartup);

        // The Relay message can arrive before the replicated participant list adds its sender.
        return !failedPeerCreations.Contains(signal.SenderId) && inbox.TryStore(signal, out _);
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

        foreach (P2pConnectionAttempt attempt in attempts.Values)
        {
            if (attempt.State != P2pAttemptState.Open || attempt.GameplayChannel == null)
                return false;
            attempt.GameplayChannel.Send(payload);
        }

        return true;
    }

    public bool TrySendGameplayTo(ulong peerId, byte[] payload)
    {
        return payload != null
            && TryGetOpenLink(peerId, out IRealtimeDataChannel channel)
            && Send(channel, payload);
    }

    public void Shutdown(string reason)
    {
        ShutdownAttempts(reason);
        configured = false;
        IsMeshOpen = false;
        HasFailedPeer = false;
    }

    private void Update()
    {
        if (!configured)
            return;

        float nowSeconds = Time.realtimeSinceStartup;
        foreach (P2pConnectionAttempt attempt in attempts.Values)
            attempt.Tick(nowSeconds);
    }

    private void CreateAttempt(ulong peerId)
    {
        if (!P2pSessionKey.TryCreate(roomId, localPeerId, peerId, out P2pSessionKey session, out _))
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
                webRtc?.StartIceDiagnostics();

            RefreshMeshState();
            PeerStateChanged?.Invoke(peerId, state, diagnostic);
        };
        attempts.Add(peerId, attempt);
        attempt.Start(Time.realtimeSinceStartup);
    }

    private void RefreshMeshState()
    {
        HasFailedPeer = failedPeerCreations.Count > 0;
        List<ulong> openPeers = new List<ulong>();
        foreach (KeyValuePair<ulong, P2pConnectionAttempt> pair in attempts)
        {
            if (pair.Value.State == P2pAttemptState.Open)
                openPeers.Add(pair.Key);
            else if (pair.Value.State == P2pAttemptState.Failed)
                HasFailedPeer = true;
        }

        IsMeshOpen = P2pMeshRequirements.IsOpen(localPeerId, participants, openPeers);
    }

    private void ShutdownAttempts(string reason)
    {
        foreach (P2pConnectionAttempt attempt in attempts.Values)
            attempt.Stop(reason);
        attempts.Clear();
        failedPeerCreations.Clear();
    }

    private void OnDestroy()
    {
        Shutdown("destroyed");
    }

    private static bool Send(IRealtimeDataChannel channel, byte[] payload)
    {
        channel.Send(payload);
        return true;
    }
}
