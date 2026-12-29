using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;

/// <summary>방장을 거치는 경기 데이터의 전달 규칙.</summary>
public static class NgoGameplayRelayPolicy
{
    /// <summary>한 메시지로 나눠 보내지 않아도 되는 크기. 이동과 전투 패킷은 이보다 훨씬 작다.</summary>
    public const int MaxPayloadBytes = 1024;

    public static bool CanSend(ulong localPeerId, ulong recipientId, byte[] payload) =>
        recipientId != localPeerId && payload != null && payload.Length > 0 && payload.Length <= MaxPayloadBytes;

    /// <summary>
    /// 이동 정보는 곧 새 값이 오고 받는 쪽이 순서를 확인하므로 다시 보내지 않는다.
    /// 재전송이 쌓여 같은 연결을 쓰는 경기 시작·점수 메시지를 늦추지 않게 한다. 나머지는 순서대로, 빠짐없이 보낸다.
    /// </summary>
    public static bool CanBeLost(byte[] payload) => payload.Length > 0 && payload[0] == (byte)GameplayPacketType.MovementSnapshot;

    /// <summary>방장이 받은 메시지를 처리해도 되는지. 보낸 사람을 속였거나 받을 사람이 방에 없으면 버린다.</summary>
    public static bool CanHostAccept(ulong transportSenderId, ulong hostId, ulong senderId, ulong recipientId,
        IReadOnlyCollection<ulong> connectedPeerIds)
    {
        if (transportSenderId != senderId || senderId == hostId || senderId == recipientId || connectedPeerIds == null)
            return false;

        foreach (ulong peerId in connectedPeerIds)
            if (peerId == recipientId)
                return true;
        return false;
    }
}

/// <summary>
/// 직접 연결에 실패한 두 사람의 경기 데이터를 NGO 연결(방장)로 전달한다.
/// 방장이 두 사람 중 하나면 바로 주고받고, 게스트끼리면 방장이 내용을 바꾸지 않고 넘겨준다.
/// </summary>
public sealed class NgoGameplayRelay : IPeerGameplayRelay
{
    private const string MessageName = "Futsal.DirectP2P.Gameplay.v1";
    private const int HeaderBytes = (sizeof(ulong) * 2) + sizeof(ushort);

    private readonly NetworkManager networkManager;
    private readonly RelayedMovementLimiter movementLimiter = new RelayedMovementLimiter();
    private bool started;

    public event Action<ulong, byte[]> PayloadReceived;

    public NgoGameplayRelay(NetworkManager networkManager)
    {
        this.networkManager = networkManager ?? throw new ArgumentNullException(nameof(networkManager));
    }

    public void Start()
    {
        if (started || !IsMessagingAvailable())
            return;

        networkManager.CustomMessagingManager.RegisterNamedMessageHandler(MessageName, Receive);
        started = true;
    }

    public void Stop()
    {
        if (!started)
            return;

        if (IsMessagingAvailable())
            networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(MessageName);
        started = false;
    }

    public bool TrySend(ulong recipientId, byte[] payload)
    {
        if (!started || !IsMessagingAvailable() || networkManager.ShutdownInProgress
            || !NgoGameplayRelayPolicy.CanSend(networkManager.LocalClientId, recipientId, payload))
            return false;
        if (NgoGameplayRelayPolicy.CanBeLost(payload) && !movementLimiter.TryPass(recipientId, UnityEngine.Time.realtimeSinceStartup))
            return true;

        ulong nextHop = networkManager.IsServer ? recipientId : NetworkManager.ServerClientId;
        return TrySendTo(nextHop, networkManager.LocalClientId, recipientId, payload);
    }

    private void Receive(ulong transportSenderId, FastBufferReader reader)
    {
        if (!TryRead(reader, out ulong senderId, out ulong recipientId, out byte[] payload))
            return;

        ulong localId = networkManager.LocalClientId;
        if (networkManager.IsServer)
        {
            if (!NgoGameplayRelayPolicy.CanHostAccept(transportSenderId, localId, senderId, recipientId,
                    networkManager.ConnectedClientsIds))
                return;

            if (recipientId != localId)
            {
                TrySendTo(recipientId, senderId, recipientId, payload);
                return;
            }
        }
        else if (transportSenderId != NetworkManager.ServerClientId || recipientId != localId)
        {
            return;
        }

        PayloadReceived?.Invoke(senderId, payload);
    }

    private bool TrySendTo(ulong nextHop, ulong senderId, ulong recipientId, byte[] payload)
    {
        try
        {
            using FastBufferWriter writer = new FastBufferWriter(HeaderBytes + payload.Length, Allocator.Temp);
            writer.WriteValueSafe(senderId);
            writer.WriteValueSafe(recipientId);
            writer.WriteValueSafe((ushort)payload.Length);
            writer.WriteBytesSafe(payload);
            NetworkDelivery delivery = NgoGameplayRelayPolicy.CanBeLost(payload)
                ? NetworkDelivery.Unreliable
                : NetworkDelivery.ReliableSequenced;
            networkManager.CustomMessagingManager.SendNamedMessage(MessageName, nextHop, writer, delivery);
            return true;
        }
        catch (Exception)
        {
            // 받을 사람이 방금 나갔을 수 있다. 참가자 목록이 갱신되면 더 보내지 않는다.
            return false;
        }
    }

    private static bool TryRead(FastBufferReader reader, out ulong senderId, out ulong recipientId, out byte[] payload)
    {
        senderId = recipientId = 0;
        payload = null;
        try
        {
            reader.ReadValueSafe(out senderId);
            reader.ReadValueSafe(out recipientId);
            reader.ReadValueSafe(out ushort length);
            if (length == 0 || length > NgoGameplayRelayPolicy.MaxPayloadBytes)
                return false;

            payload = new byte[length];
            reader.ReadBytesSafe(ref payload, length);
            return true;
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    private bool IsMessagingAvailable() => networkManager != null && networkManager.IsListening && networkManager.CustomMessagingManager != null;
}
