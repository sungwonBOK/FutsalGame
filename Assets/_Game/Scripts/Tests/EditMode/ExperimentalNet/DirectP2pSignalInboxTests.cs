using System.Collections.Generic;
using NUnit.Framework;

public sealed class DirectP2pSignalInboxTests
{
    [Test]
    public void SessionKey_CanonicalizesPeerOrdering()
    {
        Assert.That(P2pSessionKey.TryCreate("room-a", 9, 2, out P2pSessionKey key, out string reason), Is.True, reason);

        Assert.That(key.RoomId, Is.EqualTo("room-a"));
        Assert.That(key.LowerPeerId, Is.EqualTo(2));
        Assert.That(key.HigherPeerId, Is.EqualTo(9));
    }

    [Test]
    public void SessionKey_RejectsEmptyRoomAndSelfPeer()
    {
        Assert.That(P2pSessionKey.TryCreate(string.Empty, 2, 9, out _, out _), Is.False);
        Assert.That(P2pSessionKey.TryCreate("room-a", 2, 2, out _, out _), Is.False);
    }

    [Test]
    public void Inbox_RejectsSelfEmptyAndOversizedSignals()
    {
        P2pSessionKey key = CreateSession();
        P2pSignalInbox inbox = new P2pSignalInbox();

        Assert.That(DirectP2pSignal.TryCreate(key, 2, 2, DirectP2pSignalKind.Offer, "offer", out _, out _), Is.False);
        Assert.That(DirectP2pSignal.TryCreate(key, 2, 9, DirectP2pSignalKind.Offer, string.Empty, out _, out _), Is.False);
        Assert.That(DirectP2pSignal.TryCreate(key, 2, 9, DirectP2pSignalKind.Offer, new string('x', DirectP2pSignal.MaxPayloadBytes + 1), out _, out _), Is.False);
        Assert.That(inbox.TryStore(default, out _), Is.False);
    }

    [Test]
    public void Inbox_RetainsCandidateBeforeAttemptAndDrainsInArrivalOrder()
    {
        P2pSessionKey key = CreateSession();
        P2pSignalInbox inbox = new P2pSignalInbox();
        DirectP2pSignal candidate = CreateSignal(key, DirectP2pSignalKind.Candidate, "candidate-1");
        DirectP2pSignal offer = CreateSignal(key, DirectP2pSignalKind.Offer, "offer-1");

        Assert.That(inbox.TryStore(candidate, out string candidateReason), Is.True, candidateReason);
        Assert.That(inbox.TryStore(offer, out string offerReason), Is.True, offerReason);

        IReadOnlyList<DirectP2pSignal> drained = inbox.Drain(key, 9);

        Assert.That(drained, Has.Count.EqualTo(2));
        Assert.That(drained[0].Kind, Is.EqualTo(DirectP2pSignalKind.Candidate));
        Assert.That(drained[0].Payload, Is.EqualTo("candidate-1"));
        Assert.That(drained[1].Kind, Is.EqualTo(DirectP2pSignalKind.Offer));
        Assert.That(drained[1].Payload, Is.EqualTo("offer-1"));
        Assert.That(inbox.Drain(key, 9), Is.Empty);
    }

    [Test]
    public void Inbox_EvictsOldestSessionWhenMoreThanFifteenKeysAreStored()
    {
        P2pSignalInbox inbox = new P2pSignalInbox();
        List<P2pSessionKey> keys = new List<P2pSessionKey>();

        for (ulong remotePeerId = 2; remotePeerId <= 17; remotePeerId++)
        {
            Assert.That(P2pSessionKey.TryCreate("room-a", 1, remotePeerId, out P2pSessionKey key, out string keyReason), Is.True, keyReason);
            keys.Add(key);
            Assert.That(DirectP2pSignal.TryCreate(key, remotePeerId, 1, DirectP2pSignalKind.Candidate, "candidate-" + remotePeerId, out DirectP2pSignal signal, out string signalReason), Is.True, signalReason);
            Assert.That(inbox.TryStore(signal, out string storeReason), Is.True, storeReason);
        }

        Assert.That(inbox.Drain(keys[0], 1), Is.Empty);
        Assert.That(inbox.Drain(keys[1], 1), Has.Count.EqualTo(1));
    }

    [Test]
    public void Inbox_EvictsOldestSignalWhenKeyExceedsThirtyTwoSignals()
    {
        P2pSessionKey key = CreateSession();
        P2pSignalInbox inbox = new P2pSignalInbox();

        for (int index = 0; index <= 32; index++)
        {
            Assert.That(inbox.TryStore(CreateSignal(key, DirectP2pSignalKind.Candidate, "candidate-" + index), out string reason), Is.True, reason);
        }

        IReadOnlyList<DirectP2pSignal> drained = inbox.Drain(key, 9);

        Assert.That(drained, Has.Count.EqualTo(32));
        Assert.That(drained[0].Payload, Is.EqualTo("candidate-1"));
        Assert.That(drained[31].Payload, Is.EqualTo("candidate-32"));
    }

    [Test]
    public void Inbox_EvictsOldestSignalsWhenKeyExceedsSixtyFourKiB()
    {
        P2pSessionKey key = CreateSession();
        P2pSignalInbox inbox = new P2pSignalInbox();
        string thirtyTwoKiB = new string('a', 32 * 1024);

        Assert.That(inbox.TryStore(CreateSignal(key, DirectP2pSignalKind.Candidate, thirtyTwoKiB), out string firstReason), Is.True, firstReason);
        Assert.That(inbox.TryStore(CreateSignal(key, DirectP2pSignalKind.Candidate, thirtyTwoKiB), out string secondReason), Is.True, secondReason);
        Assert.That(inbox.TryStore(CreateSignal(key, DirectP2pSignalKind.Candidate, "overflow"), out string thirdReason), Is.True, thirdReason);

        IReadOnlyList<DirectP2pSignal> drained = inbox.Drain(key, 9);

        Assert.That(drained, Has.Count.EqualTo(2));
        Assert.That(drained[0].Payload, Is.EqualTo(thirtyTwoKiB));
        Assert.That(drained[1].Payload, Is.EqualTo("overflow"));
    }

    [Test]
    public void Inbox_KeepsTheOfferWhenManyCandidatesArrive()
    {
        P2pSessionKey key = CreateSession();
        P2pSignalInbox inbox = new P2pSignalInbox();
        inbox.TryStore(CreateSignal(key, DirectP2pSignalKind.Offer, "offer"), out _);

        for (int index = 0; index < 40; index++)
            inbox.TryStore(CreateSignal(key, DirectP2pSignalKind.Candidate, "candidate-" + index), out _);

        IReadOnlyList<DirectP2pSignal> drained = inbox.Drain(key, 9);
        Assert.That(drained, Has.Count.EqualTo(32));
        Assert.That(drained[0].Kind, Is.EqualTo(DirectP2pSignalKind.Offer));
        Assert.That(drained[31].Payload, Is.EqualTo("candidate-39"));
    }

    private static P2pSessionKey CreateSession()
    {
        Assert.That(P2pSessionKey.TryCreate("room-a", 2, 9, out P2pSessionKey key, out string reason), Is.True, reason);
        return key;
    }

    private static DirectP2pSignal CreateSignal(P2pSessionKey key, DirectP2pSignalKind kind, string payload)
    {
        Assert.That(DirectP2pSignal.TryCreate(key, 2, 9, kind, payload, out DirectP2pSignal signal, out string reason), Is.True, reason);
        return signal;
    }
}
