using NUnit.Framework;

public sealed class GameplayPacketCodecTests
{
    [Test]
    public void Codec_RoundTripsPacketTypeAndPayloadLength()
    {
        GameplayPacket packet = new GameplayPacket(GameplayPacketType.MovementSnapshot, new byte[] { 1, 2, 3 });

        Assert.That(GameplayPacketCodec.TryEncode(packet, out byte[] frame), Is.True);
        Assert.That(GameplayPacketCodec.TryDecode(frame, out GameplayPacket decoded), Is.True);
        Assert.That(decoded.Type, Is.EqualTo(GameplayPacketType.MovementSnapshot));
        Assert.That(decoded.Payload, Is.EqualTo(new byte[] { 1, 2, 3 }));
    }

    [Test]
    public void Codec_RejectsTruncatedAndInvalidFrames()
    {
        Assert.That(GameplayPacketCodec.TryDecode(new byte[] { 1 }, out _), Is.False);
        Assert.That(GameplayPacketCodec.TryDecode(new byte[] { 255, 0, 0 }, out _), Is.False);
        Assert.That(GameplayPacketCodec.TryDecode(new byte[] { (byte)GameplayPacketType.Combat, 3, 0, 1, 2 }, out _), Is.False);
    }

    [Test]
    public void Codec_PreservesTypeSoMovementIsNotAccidentallyDecodedAsCombat()
    {
        GameplayPacket packet = new GameplayPacket(GameplayPacketType.MovementSnapshot, new byte[] { 7 });

        Assert.That(GameplayPacketCodec.TryEncode(packet, out byte[] frame), Is.True);
        Assert.That(GameplayPacketCodec.TryDecode(frame, out GameplayPacket decoded), Is.True);
        Assert.That(decoded.Type == GameplayPacketType.Combat, Is.False);
    }
}
