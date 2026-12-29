using System;
using System.Collections.Generic;
using System.Text;
using Unity.Collections;
using Unity.Netcode;

public interface IPeerSignalTransport : IDisposable
{
    event Action<DirectP2pSignal> SignalReceived;
    void Start();
    bool TrySend(DirectP2pSignal signal, out string reason);
    void Stop();
}

public static class NgoPeerSignalTransportPolicy
{
    public static bool TryResolveTransportRecipient(bool isHost, ulong localPeerId, ulong hostPeerId, DirectP2pSignal signal, out ulong transportRecipient, out string reason)
    {
        transportRecipient = 0;
        reason = null;
        if (!signal.IsValid || signal.SenderId != localPeerId)
        {
            reason = "signal sender is invalid";
            return false;
        }

        transportRecipient = isHost ? signal.RecipientId : hostPeerId;
        return true;
    }

    public static bool CanHostForward(ulong transportSenderId, ulong localHostId, DirectP2pSignal signal, IReadOnlyCollection<ulong> activePeerIds)
    {
        return signal.IsValid
            && transportSenderId == signal.SenderId
            && signal.SenderId != localHostId
            && activePeerIds != null
            && Contains(activePeerIds, signal.RecipientId);
    }

    public static bool ShouldUnregister(bool isStarted, bool messagingAvailable) => isStarted && messagingAvailable;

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

public sealed class NgoPeerSignalTransport : IPeerSignalTransport
{
    private const string MessageName = "Futsal.DirectP2P.Signal.v2";
    private const int HeaderBytes = sizeof(ushort) + (sizeof(ulong) * 4) + sizeof(ushort) + sizeof(byte) + sizeof(ushort) + (sizeof(byte) * 2) + sizeof(ushort);

    private readonly NetworkManager networkManager;
    private readonly P2pSignalFrameCodec frameCodec = new P2pSignalFrameCodec();
    private ushort nextMessageId;
    private bool started;

    public event Action<DirectP2pSignal> SignalReceived;

    public NgoPeerSignalTransport(NetworkManager networkManager)
    {
        this.networkManager = networkManager ?? throw new ArgumentNullException(nameof(networkManager));
    }

    public void Start()
    {
        if (started || !IsMessagingAvailable())
            return;

        networkManager.CustomMessagingManager.RegisterNamedMessageHandler(MessageName, ReceiveFrame);
        started = true;
    }

    public bool TrySend(DirectP2pSignal signal, out string reason)
    {
        reason = null;
        if (!started || !networkManager.IsListening || !NgoPeerSignalTransportPolicy.TryResolveTransportRecipient(
                networkManager.IsServer, networkManager.LocalClientId, NetworkManager.ServerClientId, signal, out ulong transportRecipient, out reason))
            return false;

        if (!frameCodec.TryFragment(signal, nextMessageId++, out IReadOnlyList<P2pSignalFrame> frames, out reason))
            return false;

        try
        {
            foreach (P2pSignalFrame frame in frames)
                SendFrame(transportRecipient, frame);
            return true;
        }
        catch (Exception)
        {
            reason = "signal send failed";
            return false;
        }
    }

    public void Stop()
    {
        if (!started)
            return;

        if (NgoPeerSignalTransportPolicy.ShouldUnregister(started, IsMessagingAvailable()))
            networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(MessageName);
        started = false;
    }

    public void Dispose() => Stop();

    private void ReceiveFrame(ulong transportSenderId, FastBufferReader reader)
    {
        if (!TryReadFrame(reader, out P2pSignalFrame frame))
            return;

        if (networkManager.IsServer)
        {
            if (!NgoPeerSignalTransportPolicy.CanHostForward(transportSenderId, networkManager.LocalClientId, frame.ToSignalEnvelope(), networkManager.ConnectedClientsIds))
                return;

            if (frame.RecipientId == networkManager.LocalClientId)
                TryDeliver(frame);
            else
                SendFrame(frame.RecipientId, frame);
            return;
        }

        if (transportSenderId == NetworkManager.ServerClientId && frame.RecipientId == networkManager.LocalClientId)
            TryDeliver(frame);
    }

    private void TryDeliver(P2pSignalFrame frame)
    {
        if (frameCodec.TryAccept(frame, out DirectP2pSignal signal, out _))
            SignalReceived?.Invoke(signal);
    }

    private void SendFrame(ulong recipientId, P2pSignalFrame frame)
    {
        byte[] roomBytes = Encoding.UTF8.GetBytes(frame.Session.RoomId);
        int size = HeaderBytes + roomBytes.Length + frame.PayloadBytes.Length;
        using FastBufferWriter writer = new FastBufferWriter(size, Allocator.Temp);
        writer.WriteValueSafe((ushort)roomBytes.Length);
        writer.WriteBytesSafe(roomBytes);
        writer.WriteValueSafe(frame.Session.LowerPeerId);
        writer.WriteValueSafe(frame.Session.HigherPeerId);
        writer.WriteValueSafe(frame.Session.Attempt);
        writer.WriteValueSafe(frame.SenderId);
        writer.WriteValueSafe(frame.RecipientId);
        writer.WriteValueSafe((byte)frame.Kind);
        writer.WriteValueSafe(frame.MessageId);
        writer.WriteValueSafe(frame.FragmentIndex);
        writer.WriteValueSafe(frame.FragmentCount);
        writer.WriteValueSafe((ushort)frame.PayloadBytes.Length);
        writer.WriteBytesSafe(frame.PayloadBytes);
        networkManager.CustomMessagingManager.SendNamedMessage(MessageName, recipientId, writer);
    }

    private static bool TryReadFrame(FastBufferReader reader, out P2pSignalFrame frame)
    {
        frame = default;
        try
        {
            reader.ReadValueSafe(out ushort roomLength);
            if (roomLength == 0 || roomLength > 256)
                return false;
            byte[] roomBytes = new byte[roomLength];
            reader.ReadBytesSafe(ref roomBytes, roomLength);
            reader.ReadValueSafe(out ulong lowerPeerId);
            reader.ReadValueSafe(out ulong higherPeerId);
            reader.ReadValueSafe(out ushort attempt);
            reader.ReadValueSafe(out ulong senderId);
            reader.ReadValueSafe(out ulong recipientId);
            reader.ReadValueSafe(out byte kindValue);
            reader.ReadValueSafe(out ushort messageId);
            reader.ReadValueSafe(out byte fragmentIndex);
            reader.ReadValueSafe(out byte fragmentCount);
            reader.ReadValueSafe(out ushort payloadLength);
            if (payloadLength == 0 || payloadLength > P2pSignalFrameCodec.MaxFramePayloadBytes
                || !P2pSessionKey.TryCreate(Encoding.UTF8.GetString(roomBytes), lowerPeerId, higherPeerId, out P2pSessionKey session, out _, attempt))
                return false;
            byte[] payload = new byte[payloadLength];
            reader.ReadBytesSafe(ref payload, payloadLength);
            frame = new P2pSignalFrame(session, senderId, recipientId, (DirectP2pSignalKind)kindValue, messageId, fragmentIndex, fragmentCount, payload);
            return true;
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    private bool IsMessagingAvailable() => networkManager != null && networkManager.IsListening && networkManager.CustomMessagingManager != null;
}

internal static class P2pSignalFrameExtensions
{
    public static DirectP2pSignal ToSignalEnvelope(this P2pSignalFrame frame)
    {
        DirectP2pSignal.TryCreate(frame.Session, frame.SenderId, frame.RecipientId, frame.Kind, "frame", out DirectP2pSignal signal, out _);
        return signal;
    }
}
