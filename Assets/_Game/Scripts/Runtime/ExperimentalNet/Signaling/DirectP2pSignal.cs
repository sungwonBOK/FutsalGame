using System;
using System.Text;

public enum DirectP2pSignalKind : byte
{
    Offer,
    Answer,
    Candidate
}

public readonly struct DirectP2pSignal
{
    public const int MaxPayloadBytes = P2pSignalFrameCodec.MaxFramePayloadBytes * P2pSignalFrameCodec.MaxFragmentsPerSignal;

    public P2pSessionKey Session { get; }
    public ulong SenderId { get; }
    public ulong RecipientId { get; }
    public DirectP2pSignalKind Kind { get; }
    public string Payload { get; }

    private DirectP2pSignal(P2pSessionKey session, ulong senderId, ulong recipientId, DirectP2pSignalKind kind, string payload)
    {
        Session = session;
        SenderId = senderId;
        RecipientId = recipientId;
        Kind = kind;
        Payload = payload;
    }

    public static bool TryCreate(
        P2pSessionKey session,
        ulong senderId,
        ulong recipientId,
        DirectP2pSignalKind kind,
        string payload,
        out DirectP2pSignal signal,
        out string reason)
    {
        signal = default;
        reason = null;

        if (!session.Contains(senderId) || !session.Contains(recipientId) || senderId == recipientId)
        {
            reason = "signal peers do not match session";
            return false;
        }

        if (!Enum.IsDefined(typeof(DirectP2pSignalKind), kind))
        {
            reason = "signal kind is invalid";
            return false;
        }

        if (string.IsNullOrEmpty(payload))
        {
            reason = "signal payload is required";
            return false;
        }

        if (Encoding.UTF8.GetByteCount(payload) > MaxPayloadBytes)
        {
            reason = "signal payload exceeds the allowed size";
            return false;
        }

        signal = new DirectP2pSignal(session, senderId, recipientId, kind, payload);
        return true;
    }

    public bool IsValid => TryCreate(Session, SenderId, RecipientId, Kind, Payload, out _, out _);
}
