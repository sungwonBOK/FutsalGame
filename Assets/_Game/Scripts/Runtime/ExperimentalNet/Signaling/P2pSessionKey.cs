using System;

public readonly struct P2pSessionKey : IEquatable<P2pSessionKey>
{
    public string RoomId { get; }
    public ulong LowerPeerId { get; }
    public ulong HigherPeerId { get; }

    private P2pSessionKey(string roomId, ulong lowerPeerId, ulong higherPeerId)
    {
        RoomId = roomId;
        LowerPeerId = lowerPeerId;
        HigherPeerId = higherPeerId;
    }

    public static bool TryCreate(string roomId, ulong firstPeerId, ulong secondPeerId, out P2pSessionKey key, out string reason)
    {
        key = default;
        reason = null;

        if (string.IsNullOrWhiteSpace(roomId))
        {
            reason = "room id is required";
            return false;
        }

        if (firstPeerId == secondPeerId)
        {
            reason = "peers must be distinct";
            return false;
        }

        key = firstPeerId < secondPeerId
            ? new P2pSessionKey(roomId, firstPeerId, secondPeerId)
            : new P2pSessionKey(roomId, secondPeerId, firstPeerId);
        return true;
    }

    public bool Contains(ulong peerId) => peerId == LowerPeerId || peerId == HigherPeerId;

    public bool Equals(P2pSessionKey other)
    {
        return string.Equals(RoomId, other.RoomId, StringComparison.Ordinal)
            && LowerPeerId == other.LowerPeerId
            && HigherPeerId == other.HigherPeerId;
    }

    public override bool Equals(object obj) => obj is P2pSessionKey other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(RoomId, LowerPeerId, HigherPeerId);

    public static bool operator ==(P2pSessionKey left, P2pSessionKey right) => left.Equals(right);

    public static bool operator !=(P2pSessionKey left, P2pSessionKey right) => !left.Equals(right);
}
