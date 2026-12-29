using System;

/// <summary>한 방에서 두 사람이 하는 직접 연결 시도 하나. 다시 시도할 때마다 <see cref="Attempt"/>가 커져 이전 시도의 늦은 신호와 섞이지 않는다.</summary>
public readonly struct P2pSessionKey : IEquatable<P2pSessionKey>
{
    public string RoomId { get; }
    public ulong LowerPeerId { get; }
    public ulong HigherPeerId { get; }
    public ushort Attempt { get; }

    private P2pSessionKey(string roomId, ulong lowerPeerId, ulong higherPeerId, ushort attempt)
    {
        RoomId = roomId;
        LowerPeerId = lowerPeerId;
        HigherPeerId = higherPeerId;
        Attempt = attempt;
    }

    public static bool TryCreate(string roomId, ulong firstPeerId, ulong secondPeerId, out P2pSessionKey key, out string reason, ushort attempt = 0)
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
            ? new P2pSessionKey(roomId, firstPeerId, secondPeerId, attempt)
            : new P2pSessionKey(roomId, secondPeerId, firstPeerId, attempt);
        return true;
    }

    public bool Contains(ulong peerId) => peerId == LowerPeerId || peerId == HigherPeerId;

    public bool Equals(P2pSessionKey other)
    {
        return string.Equals(RoomId, other.RoomId, StringComparison.Ordinal)
            && LowerPeerId == other.LowerPeerId
            && HigherPeerId == other.HigherPeerId
            && Attempt == other.Attempt;
    }

    public override bool Equals(object obj) => obj is P2pSessionKey other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(RoomId, LowerPeerId, HigherPeerId, Attempt);

    public static bool operator ==(P2pSessionKey left, P2pSessionKey right) => left.Equals(right);

    public static bool operator !=(P2pSessionKey left, P2pSessionKey right) => !left.Equals(right);
}
