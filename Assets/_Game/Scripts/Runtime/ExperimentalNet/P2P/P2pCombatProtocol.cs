using System;
using UnityEngine;

public enum P2pCombatMessageKind : byte
{
    ActionStart = 1,
    InteractionRequest = 2,
    InteractionResult = 3,
    GrabStarted = 4,
    GrabReleased = 5,
    ActionCancel = 6
}

public enum P2pCombatResolution : byte
{
    Hit = 1,
    Block = 2,
    Evade = 3
}

public readonly struct P2pCombatMessage
{
    public P2pCombatMessageKind Kind { get; }
    public uint ActionId { get; }
    public ushort Sequence { get; }
    public CombatActionKind ActionKind { get; }
    public P2pCombatResolution Resolution { get; }
    public Vector3 Origin { get; }
    public Vector3 Direction { get; }
    /// <summary>GrabStarted에서 잡은 사람. 이 메시지는 잡힌 사람이 모두에게 보내므로 따로 적는다.</summary>
    public ulong AttackerId { get; }

    public P2pCombatMessage(
        P2pCombatMessageKind kind,
        uint actionId,
        ushort sequence,
        CombatActionKind actionKind,
        P2pCombatResolution resolution,
        Vector3 origin,
        Vector3 direction,
        ulong attackerId = 0)
    {
        Kind = kind;
        ActionId = actionId;
        Sequence = sequence;
        ActionKind = actionKind;
        Resolution = resolution;
        Origin = origin;
        Direction = direction;
        AttackerId = attackerId;
    }
}

/// <summary>Fixed-size, versioned payloads for the reliable direct-P2P combat channel.</summary>
public static class P2pCombatCodec
{
    // 2: 동작 값을 CombatActionKind(0부터)로 통일했다. 예전 빌드의 패킷은 거부한다.
    // 3: 잡기 시작에 잡은 사람을 적는다.
    private const byte Version = 3;
    public const int PacketSize = 42;

    public static bool TryEncode(P2pCombatMessage message, out byte[] payload)
    {
        payload = null;
        if (!IsKnown(message.Kind) || !IsKnown(message.ActionKind) || !IsKnown(message.Resolution))
            return false;

        payload = new byte[PacketSize];
        payload[0] = Version;
        payload[1] = (byte)message.Kind;
        WriteUInt32(payload, 2, message.ActionId);
        WriteUInt16(payload, 6, message.Sequence);
        payload[8] = (byte)message.ActionKind;
        payload[9] = (byte)message.Resolution;
        WriteVector3(payload, 10, message.Origin);
        WriteVector3(payload, 22, message.Direction);
        Buffer.BlockCopy(BitConverter.GetBytes(message.AttackerId), 0, payload, 34, sizeof(ulong));
        return true;
    }

    public static bool TryDecode(byte[] payload, out P2pCombatMessage message)
    {
        message = default;
        if (payload == null || payload.Length != PacketSize)
            return false;

        if (payload[0] != Version)
            return false;

        P2pCombatMessageKind kind = (P2pCombatMessageKind)payload[1];
        uint actionId = BitConverter.ToUInt32(payload, 2);
        ushort sequence = BitConverter.ToUInt16(payload, 6);
        CombatActionKind actionKind = (CombatActionKind)payload[8];
        P2pCombatResolution resolution = (P2pCombatResolution)payload[9];
        Vector3 origin = ReadVector3(payload, 10);
        Vector3 direction = ReadVector3(payload, 22);
        if (!IsKnown(kind) || !IsKnown(actionKind) || !IsKnown(resolution) || actionId == 0 || !IsFinite(origin) || !IsFinite(direction))
            return false;

        message = new P2pCombatMessage(kind, actionId, sequence, actionKind, resolution, origin, direction,
            BitConverter.ToUInt64(payload, 34));
        return true;
    }

    private static void WriteUInt16(byte[] payload, int offset, ushort value)
    {
        Buffer.BlockCopy(BitConverter.GetBytes(value), 0, payload, offset, sizeof(ushort));
    }

    private static void WriteUInt32(byte[] payload, int offset, uint value)
    {
        Buffer.BlockCopy(BitConverter.GetBytes(value), 0, payload, offset, sizeof(uint));
    }

    private static void WriteVector3(byte[] payload, int offset, Vector3 value)
    {
        WriteFloat(payload, offset, value.x);
        WriteFloat(payload, offset + sizeof(float), value.y);
        WriteFloat(payload, offset + (sizeof(float) * 2), value.z);
    }

    private static Vector3 ReadVector3(byte[] payload, int offset)
    {
        return new Vector3(
            BitConverter.ToSingle(payload, offset),
            BitConverter.ToSingle(payload, offset + sizeof(float)),
            BitConverter.ToSingle(payload, offset + (sizeof(float) * 2)));
    }

    private static void WriteFloat(byte[] payload, int offset, float value)
    {
        Buffer.BlockCopy(BitConverter.GetBytes(value), 0, payload, offset, sizeof(float));
    }

    private static bool IsFinite(Vector3 value)
    {
        return !float.IsNaN(value.x) && !float.IsNaN(value.y) && !float.IsNaN(value.z)
            && !float.IsInfinity(value.x) && !float.IsInfinity(value.y) && !float.IsInfinity(value.z);
    }

    private static bool IsKnown(P2pCombatMessageKind value) => value >= P2pCombatMessageKind.ActionStart && value <= P2pCombatMessageKind.ActionCancel;
    private static bool IsKnown(CombatActionKind value) => value <= CombatActionKind.Grab;
    private static bool IsKnown(P2pCombatResolution value) => value >= P2pCombatResolution.Hit && value <= P2pCombatResolution.Evade;
}

/// <summary>잡기 메시지가 누구의 잡기인지 정한다. 잡는 사람의 캐릭터가 모든 화면에서 잡기를 들고 있는다.</summary>
public static class P2pGrabPolicy
{
    /// <summary>시작은 잡힌 사람이, 놓기는 잡은 사람이 알린다.</summary>
    public static ulong GetHolder(P2pCombatMessage message, ulong senderPeerId) =>
        message.Kind == P2pCombatMessageKind.GrabStarted ? message.AttackerId : senderPeerId;
}

/// <summary>Presentation rules for interaction results received by the attacking peer.</summary>
public static class P2pCombatPresentationPolicy
{
    public static bool ShouldReplayRemoteBlock(P2pCombatResolution resolution)
    {
        return resolution == P2pCombatResolution.Block;
    }
}
