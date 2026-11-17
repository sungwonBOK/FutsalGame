using System.Collections.Generic;
using NUnit.Framework;

public sealed class DirectP2pSignalFrameCodecTests
{
    [Test]
    public void Codec_RoundTripsValidOfferWithCompleteEnvelope()
    {
        DirectP2pSignal signal = CreateSignal(DirectP2pSignalKind.Offer, "offer-payload");
        P2pSignalFrameCodec sender = new P2pSignalFrameCodec();
        P2pSignalFrameCodec receiver = new P2pSignalFrameCodec();

        Assert.That(sender.TryFragment(signal, 7, out IReadOnlyList<P2pSignalFrame> frames, out string fragmentReason), Is.True, fragmentReason);
        Assert.That(frames.Count, Is.EqualTo(1));
        Assert.That(receiver.TryAccept(frames[0], out DirectP2pSignal roundTripped, out string acceptReason), Is.True, acceptReason);

        Assert.That(roundTripped.Session, Is.EqualTo(signal.Session));
        Assert.That(roundTripped.SenderId, Is.EqualTo(2));
        Assert.That(roundTripped.RecipientId, Is.EqualTo(9));
        Assert.That(roundTripped.Kind, Is.EqualTo(DirectP2pSignalKind.Offer));
        Assert.That(roundTripped.Payload, Is.EqualTo("offer-payload"));
    }

    [Test]
    public void Codec_FragmentsPayloadBelowNineHundredByteNgoLimitAndReassemblesInOrder()
    {
        DirectP2pSignal signal = CreateSignal(DirectP2pSignalKind.Candidate, new string('c', 1801));
        P2pSignalFrameCodec sender = new P2pSignalFrameCodec();
        P2pSignalFrameCodec receiver = new P2pSignalFrameCodec();

        Assert.That(sender.TryFragment(signal, 8, out IReadOnlyList<P2pSignalFrame> frames, out string fragmentReason), Is.True, fragmentReason);
        Assert.That(frames.Count, Is.EqualTo(3));
        Assert.That(frames[0].PayloadBytes.Length, Is.LessThanOrEqualTo(900));
        Assert.That(frames[1].PayloadBytes.Length, Is.LessThanOrEqualTo(900));
        Assert.That(frames[2].PayloadBytes.Length, Is.LessThanOrEqualTo(900));

        Assert.That(receiver.TryAccept(frames[0], out _, out string firstReason), Is.False, firstReason);
        Assert.That(receiver.TryAccept(frames[1], out _, out string secondReason), Is.False, secondReason);
        Assert.That(receiver.TryAccept(frames[2], out DirectP2pSignal roundTripped, out string finalReason), Is.True, finalReason);
        Assert.That(roundTripped.Payload, Is.EqualTo(new string('c', 1801)));
    }

    [Test]
    public void Codec_RejectsInconsistentFragmentsWithoutLeakingPayloadIntoReason()
    {
        const string privateCandidate = "candidate:private-value";
        DirectP2pSignal signal = CreateSignal(DirectP2pSignalKind.Candidate, privateCandidate + new string('c', 1000));
        P2pSignalFrameCodec sender = new P2pSignalFrameCodec();
        P2pSignalFrameCodec receiver = new P2pSignalFrameCodec();

        Assert.That(sender.TryFragment(signal, 9, out IReadOnlyList<P2pSignalFrame> frames, out string fragmentReason), Is.True, fragmentReason);
        P2pSignalFrame inconsistent = frames[1].WithFragmentCount(3);

        Assert.That(receiver.TryAccept(frames[0], out _, out string firstReason), Is.False, firstReason);
        Assert.That(receiver.TryAccept(inconsistent, out _, out string inconsistentReason), Is.False);
        Assert.That(inconsistentReason, Does.Not.Contain(privateCandidate));
    }

    [Test]
    public void Codec_RejectsInvalidEnvelope()
    {
        P2pSignalFrameCodec codec = new P2pSignalFrameCodec();
        P2pSignalFrame invalid = new P2pSignalFrame(default, 2, 9, DirectP2pSignalKind.Offer, 4, 0, 1, new byte[] { 1 });

        Assert.That(codec.TryAccept(invalid, out _, out string reason), Is.False);
        Assert.That(reason, Does.Not.Contain("1"));
    }

    private static DirectP2pSignal CreateSignal(DirectP2pSignalKind kind, string payload)
    {
        Assert.That(P2pSessionKey.TryCreate("room-a", 2, 9, out P2pSessionKey key, out string keyReason), Is.True, keyReason);
        Assert.That(DirectP2pSignal.TryCreate(key, 2, 9, kind, payload, out DirectP2pSignal signal, out string reason), Is.True, reason);
        return signal;
    }
}
