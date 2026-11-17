using System;
using System.Collections.Generic;
using System.Text;

public readonly struct P2pSignalFrame
{
    public P2pSessionKey Session { get; }
    public ulong SenderId { get; }
    public ulong RecipientId { get; }
    public DirectP2pSignalKind Kind { get; }
    public ushort MessageId { get; }
    public byte FragmentIndex { get; }
    public byte FragmentCount { get; }
    public byte[] PayloadBytes { get; }

    public P2pSignalFrame(
        P2pSessionKey session,
        ulong senderId,
        ulong recipientId,
        DirectP2pSignalKind kind,
        ushort messageId,
        byte fragmentIndex,
        byte fragmentCount,
        byte[] payloadBytes)
    {
        Session = session;
        SenderId = senderId;
        RecipientId = recipientId;
        Kind = kind;
        MessageId = messageId;
        FragmentIndex = fragmentIndex;
        FragmentCount = fragmentCount;
        PayloadBytes = payloadBytes;
    }

    public P2pSignalFrame WithFragmentCount(byte fragmentCount)
    {
        return new P2pSignalFrame(Session, SenderId, RecipientId, Kind, MessageId, FragmentIndex, fragmentCount, PayloadBytes);
    }
}

public sealed class P2pSignalFrameCodec
{
    public const int MaxFramePayloadBytes = 900;
    public const int MaxFragmentsPerSignal = 64;

    private readonly Dictionary<FrameMessageKey, PendingMessage> pendingMessages = new Dictionary<FrameMessageKey, PendingMessage>();

    public bool TryFragment(DirectP2pSignal signal, ushort messageId, out IReadOnlyList<P2pSignalFrame> frames, out string reason)
    {
        frames = Array.Empty<P2pSignalFrame>();
        reason = null;
        if (!signal.IsValid)
        {
            reason = "signal envelope is invalid";
            return false;
        }

        byte[] payloadBytes = Encoding.UTF8.GetBytes(signal.Payload);
        int fragmentCount = (payloadBytes.Length + MaxFramePayloadBytes - 1) / MaxFramePayloadBytes;
        if (fragmentCount == 0 || fragmentCount > MaxFragmentsPerSignal)
        {
            reason = "signal payload cannot be framed";
            return false;
        }

        P2pSignalFrame[] result = new P2pSignalFrame[fragmentCount];
        for (int index = 0; index < fragmentCount; index++)
        {
            int offset = index * MaxFramePayloadBytes;
            int length = Math.Min(MaxFramePayloadBytes, payloadBytes.Length - offset);
            byte[] payloadPart = new byte[length];
            Buffer.BlockCopy(payloadBytes, offset, payloadPart, 0, length);
            result[index] = new P2pSignalFrame(
                signal.Session,
                signal.SenderId,
                signal.RecipientId,
                signal.Kind,
                messageId,
                (byte)index,
                (byte)fragmentCount,
                payloadPart);
        }

        frames = result;
        return true;
    }

    public bool TryAccept(P2pSignalFrame frame, out DirectP2pSignal signal, out string reason)
    {
        signal = default;
        reason = null;
        if (!IsValidFrame(frame))
        {
            reason = "signal frame is invalid";
            return false;
        }

        FrameMessageKey key = new FrameMessageKey(frame);
        if (!pendingMessages.TryGetValue(key, out PendingMessage pending))
        {
            pending = new PendingMessage(frame.FragmentCount);
            pendingMessages.Add(key, pending);
        }
        else if (pending.FragmentCount != frame.FragmentCount)
        {
            reason = "signal fragments are inconsistent";
            return false;
        }

        pending.Add(frame);
        if (!pending.IsComplete)
        {
            reason = "signal is awaiting remaining fragments";
            return false;
        }

        pendingMessages.Remove(key);
        string payload = Encoding.UTF8.GetString(pending.Join());
        if (!DirectP2pSignal.TryCreate(frame.Session, frame.SenderId, frame.RecipientId, frame.Kind, payload, out signal, out _))
        {
            reason = "reassembled signal is invalid";
            return false;
        }

        return true;
    }

    private static bool IsValidFrame(P2pSignalFrame frame)
    {
        return frame.Session.Contains(frame.SenderId)
            && frame.Session.Contains(frame.RecipientId)
            && frame.SenderId != frame.RecipientId
            && Enum.IsDefined(typeof(DirectP2pSignalKind), frame.Kind)
            && frame.FragmentCount > 0
            && frame.FragmentCount <= MaxFragmentsPerSignal
            && frame.FragmentIndex < frame.FragmentCount
            && frame.PayloadBytes != null
            && frame.PayloadBytes.Length > 0
            && frame.PayloadBytes.Length <= MaxFramePayloadBytes;
    }

    private readonly struct FrameMessageKey : IEquatable<FrameMessageKey>
    {
        private readonly P2pSessionKey session;
        private readonly ulong senderId;
        private readonly ulong recipientId;
        private readonly DirectP2pSignalKind kind;
        private readonly ushort messageId;

        public FrameMessageKey(P2pSignalFrame frame)
        {
            session = frame.Session;
            senderId = frame.SenderId;
            recipientId = frame.RecipientId;
            kind = frame.Kind;
            messageId = frame.MessageId;
        }

        public bool Equals(FrameMessageKey other)
        {
            return session.Equals(other.session)
                && senderId == other.senderId
                && recipientId == other.recipientId
                && kind == other.kind
                && messageId == other.messageId;
        }

        public override bool Equals(object obj) => obj is FrameMessageKey other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(session, senderId, recipientId, kind, messageId);
    }

    private sealed class PendingMessage
    {
        private readonly byte[][] fragments;
        private int receivedCount;

        public int FragmentCount => fragments.Length;
        public bool IsComplete => receivedCount == fragments.Length;

        public PendingMessage(byte fragmentCount)
        {
            fragments = new byte[fragmentCount][];
        }

        public void Add(P2pSignalFrame frame)
        {
            if (fragments[frame.FragmentIndex] != null)
                return;

            fragments[frame.FragmentIndex] = frame.PayloadBytes;
            receivedCount++;
        }

        public byte[] Join()
        {
            int length = 0;
            foreach (byte[] fragment in fragments)
                length += fragment.Length;

            byte[] result = new byte[length];
            int offset = 0;
            foreach (byte[] fragment in fragments)
            {
                Buffer.BlockCopy(fragment, 0, result, offset, fragment.Length);
                offset += fragment.Length;
            }

            return result;
        }
    }
}
