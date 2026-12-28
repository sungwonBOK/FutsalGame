using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Routes human combat through the direct gameplay transport. The defending
/// local player resolves an addressed interaction request exactly once.
/// </summary>
[DisallowMultipleComponent]
public sealed class DirectP2pCombatSync : MonoBehaviour
{
    private const float ResolvedIdRetentionSeconds = 8f;

    private readonly Dictionary<uint, PendingAction> pendingActions = new Dictionary<uint, PendingAction>();
    private readonly Dictionary<IncomingActionId, P2pCombatMessage> resolvedRequests = new Dictionary<IncomingActionId, P2pCombatMessage>();
    private readonly Dictionary<IncomingActionId, float> resolvedRequestExpiresAt = new Dictionary<IncomingActionId, float>();
    private readonly Dictionary<uint, float> retainedIds = new Dictionary<uint, float>();

    private NetworkPlayerAgent playerAgent;
    private NetworkCombatReceiver Receiver => playerAgent != null ? playerAgent.CombatReceiver : null;
    private P2pPresentationDispatcher presentation;
    private IGameplayTransport transport;
    private uint nextActionId;
    private ushort nextSequence;
    private uint activeGrabId;
    private bool testingConfigured;
    private bool isLocalHuman;

    public bool IsReady => transport != null && transport.IsReady && IsHumanMatchPlayer()
        && (testingConfigured || P2pGameplayTransport.Current?.HasRemotePeers == true);
    public bool HasActiveLocalGrab => activeGrabId != 0;

    private void Awake()
    {
        playerAgent = GetComponent<NetworkPlayerAgent>();
        presentation = GetComponent<P2pPresentationDispatcher>();
    }

    private void Update()
    {
        if (!testingConfigured && transport != P2pGameplayTransport.Current)
            ConfigureTransport(P2pGameplayTransport.Current);

        PruneRetainedIds();
        if (!IsReady)
        {
            pendingActions.Clear();
            return;
        }

        if (!IsLocalHumanPlayer())
            return;

        List<uint> expired = null;
        List<(uint ActionId, NetworkPlayerAgent Target)> requestsToSend = null;
        foreach (KeyValuePair<uint, PendingAction> pair in pendingActions)
        {
            PendingAction pending = pair.Value;
            if (Time.time >= pending.ExpiresAt)
            {
                (expired ??= new List<uint>()).Add(pair.Key);
                continue;
            }

            if (pending.RequestSent || Time.time < pending.ContactAt
                || Receiver == null
                || !Receiver.TryFindInteractionTarget(pending.ActionKind, pending.Direction, out CharacterState target)
                || !target.TryGetComponent(out NetworkPlayerAgent targetAgent))
            {
                continue;
            }

            (requestsToSend ??= new List<(uint, NetworkPlayerAgent)>()).Add((pair.Key, targetAgent));
        }

        if (requestsToSend != null)
        {
            foreach ((uint actionId, NetworkPlayerAgent target) in requestsToSend)
            {
                if (target == null || !target.IsSpawned)
                    continue;

                PendingAction pending = pendingActions[actionId];
                pending.RequestSent = true;
                pendingActions[actionId] = pending;
                if (target.IsAIControlled)
                {
                    playerAgent.RequestAiContactRpc(target.NetworkObjectId, pending.ActionKind, pending.Direction);
                    continue;
                }
                TrySendInteractionRequest(target.OwnerClientId, new P2pCombatMessage(
                    P2pCombatMessageKind.InteractionRequest, actionId, nextSequence++, pending.ActionKind,
                    P2pCombatResolution.Hit, pending.Origin, pending.Direction));
            }
        }

        if (expired != null)
            foreach (uint actionId in expired)
                pendingActions.Remove(actionId);
    }

    public bool TryBeginLocalAction(CombatActionKind actionKind, Vector3 direction, float contactDelay, float lifetime)
    {
        if (!IsReady || !IsLocalHumanPlayer())
            return false;

        uint actionId = ++nextActionId;
        if (actionId == 0)
            actionId = ++nextActionId;

        Vector3 normalizedDirection = CharacterMovementUtility.FlattenOrFallback(direction, transform.forward);
        PendingAction pending = new PendingAction
        {
            ActionKind = actionKind,
            Origin = transform.position,
            Direction = normalizedDirection,
            ContactAt = Time.time + Mathf.Max(0f, contactDelay),
            ExpiresAt = Time.time + Mathf.Max(contactDelay, lifetime)
        };
        pendingActions.Add(actionId, pending);
        if (!TryBroadcast(new P2pCombatMessage(P2pCombatMessageKind.ActionStart, actionId, nextSequence++, actionKind,
                P2pCombatResolution.Hit, pending.Origin, pending.Direction)))
        {
            pendingActions.Remove(actionId);
            return false;
        }

        if (actionKind != CombatActionKind.PowerStun)
            presentation?.TryPresent(new P2pPresentationRequest(actionId, P2pPresentationRouting.FromCombat(actionKind), pending.Origin));
        return true;
    }

    public bool TryCancelPendingLocalAction(uint actionId)
    {
        if (!pendingActions.TryGetValue(actionId, out PendingAction pending) || pending.RequestSent
            || presentation == null || !presentation.TryCancel(actionId))
        {
            return false;
        }

        if (!TryBroadcast(new P2pCombatMessage(P2pCombatMessageKind.ActionCancel, actionId, nextSequence++, pending.ActionKind,
                P2pCombatResolution.Hit, pending.Origin, pending.Direction)))
        {
            return false;
        }

        pendingActions.Remove(actionId);
        return true;
    }

    public void SendGrabReleased()
    {
        if (activeGrabId == 0)
            return;

        TryBroadcast(new P2pCombatMessage(P2pCombatMessageKind.GrabReleased, activeGrabId, nextSequence++,
            CombatActionKind.Grab, P2pCombatResolution.Hit, transform.position, transform.forward));
        activeGrabId = 0;
    }

    public void ConfigureForTesting(IGameplayTransport nextTransport, ulong ownerPeerId, bool isLocalHuman)
    {
        testingConfigured = true;
        this.isLocalHuman = isLocalHuman;
        ConfigureTransport(nextTransport);
    }

    public bool TrySendInteractionRequestForTesting(ulong targetPeerId, P2pCombatMessage message) => TrySendInteractionRequest(targetPeerId, message);
    public bool TryBroadcastForTesting(P2pCombatMessage message) => TryBroadcast(message);

    public bool TryResolveIncomingForTesting(ulong senderPeerId, P2pCombatMessage request, Func<P2pCombatResolution> resolve)
    {
        if (request.Kind != P2pCombatMessageKind.InteractionRequest || resolve == null)
            return false;
        return TryResolveIncoming(senderPeerId, request, resolve);
    }

    private void ConfigureTransport(IGameplayTransport nextTransport)
    {
        if (transport == nextTransport)
            return;
        if (transport != null)
            transport.PacketReceived -= HandlePacketReceived;
        transport = nextTransport;
        pendingActions.Clear();
        if (transport != null)
            transport.PacketReceived += HandlePacketReceived;
    }

    private void HandlePacketReceived(ulong senderPeerId, GameplayPacket packet)
    {
        if (packet.Type != GameplayPacketType.Combat || !P2pCombatCodec.TryDecode(packet.Payload, out P2pCombatMessage message))
            return;

        bool isFromThisRemotePlayer = IsRemoteHumanPlayer() && playerAgent.OwnerClientId == senderPeerId;
        switch (message.Kind)
        {
            case P2pCombatMessageKind.ActionStart:
                if (isFromThisRemotePlayer && message.ActionKind != CombatActionKind.PowerStun)
                    presentation?.TryPresent(new P2pPresentationRequest(message.ActionId, P2pPresentationRouting.FromCombat(message.ActionKind), message.Origin));
                break;
            case P2pCombatMessageKind.InteractionRequest:
                if (IsLocalHumanPlayer())
                    TryResolveIncoming(senderPeerId, message, () => Receiver.ResolveInteraction(message.ActionKind, message.Origin, senderPeerId));
                break;
            case P2pCombatMessageKind.InteractionResult:
                if (isFromThisRemotePlayer && message.Resolution == P2pCombatResolution.Block)
                    presentation?.TryPresent(new P2pPresentationRequest(message.ActionId, P2pPresentationAction.Block, message.Origin));
                if (IsLocalHumanPlayer() && !IsRetained(message.ActionId))
                    ReceiveInteractionResult(message, senderPeerId);
                break;
            case P2pCombatMessageKind.ActionCancel:
                if (isFromThisRemotePlayer)
                    presentation?.TryCancel(message.ActionId);
                break;
            case P2pCombatMessageKind.GrabStarted:
                if (IsGrabHolder(message, senderPeerId) && message.ActionKind == CombatActionKind.Grab)
                {
                    Receiver?.BeginGrabOn(senderPeerId);
                    activeGrabId = message.ActionId;
                }
                break;
            case P2pCombatMessageKind.GrabReleased:
                if (IsGrabHolder(message, senderPeerId) && message.ActionId == activeGrabId)
                {
                    Receiver?.ReleaseGrab();
                    activeGrabId = 0;
                }
                break;
        }
    }

    private bool TryResolveIncoming(ulong senderPeerId, P2pCombatMessage request, Func<P2pCombatResolution> resolve)
    {
        IncomingActionId key = new IncomingActionId(senderPeerId, request.ActionId);
        if (resolvedRequests.TryGetValue(key, out P2pCombatMessage previous))
            return TrySendInteractionRequest(senderPeerId, previous);

        P2pCombatResolution resolution = resolve();
        P2pCombatMessage result = new P2pCombatMessage(P2pCombatMessageKind.InteractionResult, request.ActionId,
            nextSequence++, request.ActionKind, resolution, request.Origin, request.Direction);
        resolvedRequests.Add(key, result);
        resolvedRequestExpiresAt[key] = Time.time + ResolvedIdRetentionSeconds;
        if (!TrySendInteractionRequest(senderPeerId, result))
            return false;

        if (!testingConfigured && request.ActionKind == CombatActionKind.Grab && resolution == P2pCombatResolution.Hit)
        {
            // 잡은 사람이 놓았다고 알리면 그 사람의 캐릭터에서 찾아 풀 수 있게 기억해 둔다.
            if (NetworkCombatReceiver.TryFindHuman(senderPeerId, out NetworkPlayerAgent holder)
                && holder.TryGetComponent(out DirectP2pCombatSync holderSync))
                holderSync.activeGrabId = request.ActionId;
            TryBroadcast(new P2pCombatMessage(P2pCombatMessageKind.GrabStarted, request.ActionId, nextSequence++,
                request.ActionKind, resolution, request.Origin, request.Direction, attackerId: senderPeerId));
        }
        return true;
    }

    private void ReceiveInteractionResult(P2pCombatMessage result, ulong defenderPeerId)
    {
        if (!IsLocalHumanPlayer() || !pendingActions.Remove(result.ActionId))
            return;
        Retain(result.ActionId);
        presentation?.MarkResolved(result.ActionId);
        Receiver?.PlayResultPresentation(defenderPeerId, result.ActionKind, result.Resolution, result.Origin, result.Direction);
    }

    private bool TryBroadcast(P2pCombatMessage message)
    {
        return P2pCombatCodec.TryEncode(message, out byte[] payload)
            && transport != null
            && transport.TryBroadcast(new GameplayPacket(GameplayPacketType.Combat, payload));
    }

    private bool TrySendInteractionRequest(ulong targetPeerId, P2pCombatMessage message)
    {
        return P2pCombatCodec.TryEncode(message, out byte[] payload)
            && transport != null
            && transport.TrySendTo(targetPeerId, new GameplayPacket(GameplayPacketType.Combat, payload));
    }

    private bool IsHumanMatchPlayer() => testingConfigured || playerAgent != null && playerAgent.IsSpawned && !playerAgent.IsAIControlled;
    private bool IsLocalHumanPlayer() => testingConfigured ? isLocalHuman : IsHumanMatchPlayer() && playerAgent.IsLocalHumanPlayer;
    private bool IsRemoteHumanPlayer() => !testingConfigured && IsHumanMatchPlayer() && !playerAgent.IsLocalHumanPlayer;
    private bool IsGrabHolder(P2pCombatMessage message, ulong senderPeerId) =>
        !testingConfigured && IsHumanMatchPlayer() && playerAgent.OwnerClientId == P2pGrabPolicy.GetHolder(message, senderPeerId);
    private bool IsRetained(uint actionId) => retainedIds.TryGetValue(actionId, out float expiresAt) && Time.time < expiresAt;
    private void Retain(uint actionId) => retainedIds[actionId] = Time.time + ResolvedIdRetentionSeconds;

    private void PruneRetainedIds()
    {
        List<uint> expiredIds = null;
        foreach (KeyValuePair<uint, float> pair in retainedIds)
            if (Time.time >= pair.Value) (expiredIds ??= new List<uint>()).Add(pair.Key);
        if (expiredIds != null)
            foreach (uint actionId in expiredIds) retainedIds.Remove(actionId);

        List<IncomingActionId> expiredRequests = null;
        foreach (KeyValuePair<IncomingActionId, float> pair in resolvedRequestExpiresAt)
            if (Time.time >= pair.Value) (expiredRequests ??= new List<IncomingActionId>()).Add(pair.Key);
        if (expiredRequests != null)
            foreach (IncomingActionId key in expiredRequests)
            {
                resolvedRequestExpiresAt.Remove(key);
                resolvedRequests.Remove(key);
            }
    }

    private void OnDisable()
    {
        ConfigureTransport(null);
        pendingActions.Clear();
    }

    private struct PendingAction
    {
        public CombatActionKind ActionKind;
        public Vector3 Origin;
        public Vector3 Direction;
        public float ContactAt;
        public float ExpiresAt;
        public bool RequestSent;
    }

    private readonly struct IncomingActionId : IEquatable<IncomingActionId>
    {
        private readonly ulong senderPeerId;
        private readonly uint actionId;
        public IncomingActionId(ulong senderPeerId, uint actionId) { this.senderPeerId = senderPeerId; this.actionId = actionId; }
        public bool Equals(IncomingActionId other) => senderPeerId == other.senderPeerId && actionId == other.actionId;
        public override bool Equals(object obj) => obj is IncomingActionId other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(senderPeerId, actionId);
    }
}
