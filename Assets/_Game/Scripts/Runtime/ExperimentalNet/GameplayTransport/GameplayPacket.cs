using System;

public enum GameplayPacketType : byte
{
    MovementSnapshot,
    Combat
}

public readonly struct GameplayPacket
{
    public GameplayPacketType Type { get; }
    public byte[] Payload { get; }

    public GameplayPacket(GameplayPacketType type, byte[] payload)
    {
        Type = type;
        Payload = payload;
    }

    public bool IsValid => Enum.IsDefined(typeof(GameplayPacketType), Type)
        && Payload != null
        && Payload.Length <= GameplayPacketCodec.MaxPayloadBytes;
}
