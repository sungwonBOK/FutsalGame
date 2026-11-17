using System;

public static class GameplayPacketCodec
{
    public const int MaxPayloadBytes = 60 * 1024;
    private const int HeaderBytes = sizeof(byte) + sizeof(ushort);

    public static bool TryEncode(GameplayPacket packet, out byte[] frame)
    {
        frame = null;
        if (!packet.IsValid || packet.Payload.Length > ushort.MaxValue)
            return false;

        frame = new byte[HeaderBytes + packet.Payload.Length];
        frame[0] = (byte)packet.Type;
        Buffer.BlockCopy(BitConverter.GetBytes((ushort)packet.Payload.Length), 0, frame, 1, sizeof(ushort));
        Buffer.BlockCopy(packet.Payload, 0, frame, HeaderBytes, packet.Payload.Length);
        return true;
    }

    public static bool TryDecode(byte[] frame, out GameplayPacket packet)
    {
        packet = default;
        if (frame == null || frame.Length < HeaderBytes || !Enum.IsDefined(typeof(GameplayPacketType), (GameplayPacketType)frame[0]))
            return false;

        int payloadLength = BitConverter.ToUInt16(frame, 1);
        if (payloadLength > MaxPayloadBytes || frame.Length != HeaderBytes + payloadLength)
            return false;

        byte[] payload = new byte[payloadLength];
        Buffer.BlockCopy(frame, HeaderBytes, payload, 0, payloadLength);
        packet = new GameplayPacket((GameplayPacketType)frame[0], payload);
        return true;
    }
}
