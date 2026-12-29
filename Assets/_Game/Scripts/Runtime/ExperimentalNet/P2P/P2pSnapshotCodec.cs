using System;
using UnityEngine;

public readonly struct P2pPlayerSnapshot
{
    public ushort Sequence { get; }
    public Vector3 Position { get; }
    public float YawDegrees { get; }
    /// <summary>수평 속도. 다음 정보가 올 때까지 위치를 예측하는 데 쓴다. y는 항상 0이다.</summary>
    public Vector3 PlanarVelocity { get; }

    public P2pPlayerSnapshot(ushort sequence, Vector3 position, float yawDegrees, Vector3 planarVelocity = default)
    {
        Sequence = sequence;
        Position = position;
        YawDegrees = yawDegrees;
        PlanarVelocity = new Vector3(planarVelocity.x, 0f, planarVelocity.z);
    }
}

public static class P2pSnapshotCodec
{
    public const int PacketSize = sizeof(ushort) + (sizeof(float) * 6);

    public static bool TryEncode(P2pPlayerSnapshot snapshot, out byte[] payload)
    {
        if (!IsFinite(snapshot.Position) || !IsFinite(snapshot.PlanarVelocity) || float.IsNaN(snapshot.YawDegrees) || float.IsInfinity(snapshot.YawDegrees))
        {
            payload = null;
            return false;
        }

        payload = new byte[PacketSize];
        WriteUInt16(payload, 0, snapshot.Sequence);
        WriteFloat(payload, 2, snapshot.Position.x);
        WriteFloat(payload, 6, snapshot.Position.y);
        WriteFloat(payload, 10, snapshot.Position.z);
        WriteFloat(payload, 14, snapshot.YawDegrees);
        WriteFloat(payload, 18, snapshot.PlanarVelocity.x);
        WriteFloat(payload, 22, snapshot.PlanarVelocity.z);
        return true;
    }

    public static bool TryDecode(byte[] payload, out P2pPlayerSnapshot snapshot)
    {
        snapshot = default;

        if (payload == null || payload.Length != PacketSize)
            return false;

        ushort sequence = BitConverter.ToUInt16(payload, 0);
        Vector3 position = new Vector3(
            BitConverter.ToSingle(payload, 2),
            BitConverter.ToSingle(payload, 6),
            BitConverter.ToSingle(payload, 10));
        float yawDegrees = BitConverter.ToSingle(payload, 14);
        Vector3 planarVelocity = new Vector3(BitConverter.ToSingle(payload, 18), 0f, BitConverter.ToSingle(payload, 22));

        if (!IsFinite(position) || !IsFinite(planarVelocity) || float.IsNaN(yawDegrees) || float.IsInfinity(yawDegrees))
            return false;

        snapshot = new P2pPlayerSnapshot(sequence, position, yawDegrees, planarVelocity);
        return true;
    }

    private static void WriteUInt16(byte[] payload, int offset, ushort value)
    {
        Buffer.BlockCopy(BitConverter.GetBytes(value), 0, payload, offset, sizeof(ushort));
    }

    private static void WriteFloat(byte[] payload, int offset, float value)
    {
        Buffer.BlockCopy(BitConverter.GetBytes(value), 0, payload, offset, sizeof(float));
    }

    private static bool IsFinite(Vector3 value)
    {
        return !float.IsNaN(value.x) && !float.IsInfinity(value.x)
            && !float.IsNaN(value.y) && !float.IsInfinity(value.y)
            && !float.IsNaN(value.z) && !float.IsInfinity(value.z);
    }
}
