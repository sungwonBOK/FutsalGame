using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public sealed class P2pHostRelayTests
{
    private GameObject gameObject;
    private P2pMeshController mesh;
    private FakeGameplayRelay relay;
    private Dictionary<ulong, FakeRealtimePeerConnection> peers;

    [SetUp]
    public void SetUp()
    {
        gameObject = new GameObject("relay-test");
        mesh = gameObject.AddComponent<P2pMeshController>();
        relay = new FakeGameplayRelay();
        peers = new Dictionary<ulong, FakeRealtimePeerConnection>();
        mesh.SetGameplayRelay(relay);
        mesh.SetPeerConnectionFactory(peerId =>
        {
            FakeRealtimePeerConnection peer = new FakeRealtimePeerConnection();
            peers.Add(peerId, peer);
            return peer;
        });
    }

    [TearDown]
    public void TearDown() => UnityEngine.Object.DestroyImmediate(gameObject);

    [Test]
    public void AFailedPairUsesTheRelayWhileOthersStayDirect()
    {
        mesh.Configure("room-a", 1, new[] { 1UL, 2UL, 3UL });
        Open(2);
        Assert.That(mesh.IsMeshOpen, Is.False, "3번과는 아직 연결을 시도하는 중이다.");

        peers[3].RaiseTransportState("failed");

        Assert.That(mesh.IsMeshOpen, Is.True);
        Assert.That(mesh.HasRelayedPeer, Is.True);
        Assert.That(mesh.HasFailedPeer, Is.False);
        Assert.That(mesh.TryGetOpenLink(2, out _), Is.True);
        Assert.That(mesh.TryBroadcastGameplay(new byte[] { 7 }), Is.True);
        Assert.That(relay.SentTo, Is.EqualTo(new[] { 3UL }));
    }

    [Test]
    public void ALinkLostDuringTheMatchKeepsTheMeshOpen()
    {
        mesh.Configure("room-a", 1, new[] { 1UL, 2UL, 3UL });
        Open(2);
        Open(3);

        peers[2].CreatedChannels[0].RaiseClosed();

        Assert.That(mesh.IsMeshOpen, Is.True);
        Assert.That(mesh.TrySendGameplayTo(2, new byte[] { 1 }), Is.True);
        Assert.That(mesh.TrySendGameplayTo(3, new byte[] { 1 }), Is.True);
        Assert.That(relay.SentTo, Is.EqualTo(new[] { 2UL }));
    }

    [Test]
    public void ARelayedPayloadIsDeliveredAndSwitchesThisSideToo()
    {
        mesh.Configure("room-a", 1, new[] { 1UL, 2UL });
        Open(2);
        List<ulong> senders = new List<ulong>();
        mesh.GameplayPayloadReceived += (senderId, _) => senders.Add(senderId);

        relay.Raise(2, new byte[] { 5 });

        Assert.That(senders, Is.EqualTo(new[] { 2UL }));
        Assert.That(peers[2].DisposeCount, Is.EqualTo(1));
        Assert.That(mesh.TrySendGameplayTo(2, new byte[] { 1 }), Is.True);
        Assert.That(relay.SentTo, Is.EqualTo(new[] { 2UL }));
    }

    [Test]
    public void ARelayedPayloadFromAStrangerIsIgnored()
    {
        mesh.Configure("room-a", 1, new[] { 1UL, 2UL });
        int received = 0;
        mesh.GameplayPayloadReceived += (_, _) => received++;

        relay.Raise(9, new byte[] { 5 });
        mesh.Shutdown("left");
        relay.Raise(2, new byte[] { 5 });

        Assert.That(received, Is.Zero);
    }

    [Test]
    public void ALeavingPlayerNoLongerCountsAsRelayed()
    {
        mesh.Configure("room-a", 1, new[] { 1UL, 2UL, 3UL });
        Open(2);
        peers[3].RaiseTransportState("failed");

        mesh.Configure("room-a", 1, new[] { 1UL, 2UL });

        Assert.That(mesh.IsMeshOpen, Is.True);
        Assert.That(mesh.HasRelayedPeer, Is.False);
        Assert.That(mesh.IsPeerReachable(3), Is.False);
    }

    [Test]
    public void WithoutARelayAFailedPairStillBlocksTheMesh()
    {
        mesh.SetGameplayRelay(null);
        mesh.Configure("room-a", 1, new[] { 1UL, 2UL });

        peers[2].RaiseTransportState("failed");

        Assert.That(mesh.IsMeshOpen, Is.False);
        Assert.That(mesh.HasFailedPeer, Is.True);
        Assert.That(mesh.TrySendGameplayTo(2, new byte[] { 1 }), Is.False);
    }

    [Test]
    public void AnOpenLinkFailsAfterThreeSilentSecondsOfPlay()
    {
        P2pConnectionAttempt attempt = CreateOpenAttempt(out FakeRealtimeDataChannel channel);
        channel.RaiseMessage(new byte[] { 1 });

        float now = Advance(attempt, 0f, 2.8f);
        Assert.That(attempt.State, Is.EqualTo(P2pAttemptState.Open));

        channel.RaiseMessage(new byte[] { 1 });
        now = Advance(attempt, now, 2.8f);
        Assert.That(attempt.State, Is.EqualTo(P2pAttemptState.Open));

        Advance(attempt, now, 0.4f);
        Assert.That(attempt.State, Is.EqualTo(P2pAttemptState.Failed));
    }

    [Test]
    public void SilenceInTheLobbyOrALocalFreezeDoesNotFailALink()
    {
        P2pConnectionAttempt attempt = CreateOpenAttempt(out FakeRealtimeDataChannel channel);
        float now = Advance(attempt, 0f, 60f);
        Assert.That(attempt.State, Is.EqualTo(P2pAttemptState.Open));

        channel.RaiseMessage(new byte[] { 1 });
        attempt.Tick(now + 30f);
        Assert.That(attempt.State, Is.EqualTo(P2pAttemptState.Open));
    }

    [TestCase(3UL, 3UL, 9UL, true)]
    [TestCase(3UL, 3UL, 0UL, true)]
    [TestCase(4UL, 3UL, 9UL, false)]
    [TestCase(3UL, 3UL, 8UL, false)]
    [TestCase(3UL, 3UL, 3UL, false)]
    [TestCase(0UL, 0UL, 9UL, false)]
    public void TheHostAcceptsOnlyHonestSendersAndConnectedRecipients(
        ulong transportSenderId, ulong senderId, ulong recipientId, bool expected)
    {
        Assert.That(NgoGameplayRelayPolicy.CanHostAccept(
            transportSenderId, 0, senderId, recipientId, new[] { 0UL, 3UL, 4UL, 9UL }), Is.EqualTo(expected));
    }

    [Test]
    public void OnlySmallPayloadsForSomeoneElseAreSent()
    {
        Assert.That(NgoGameplayRelayPolicy.CanSend(1, 2, new byte[NgoGameplayRelayPolicy.MaxPayloadBytes]), Is.True);
        Assert.That(NgoGameplayRelayPolicy.CanSend(1, 2, new byte[NgoGameplayRelayPolicy.MaxPayloadBytes + 1]), Is.False);
        Assert.That(NgoGameplayRelayPolicy.CanSend(1, 1, new byte[1]), Is.False);
        Assert.That(NgoGameplayRelayPolicy.CanSend(1, 2, new byte[0]), Is.False);
    }

    [TestCase(GameplayPacketType.MovementSnapshot, true)]
    [TestCase(GameplayPacketType.Combat, false)]
    public void OnlyMovementMayBeLost(GameplayPacketType type, bool expected)
    {
        Assert.That(GameplayPacketCodec.TryEncode(new GameplayPacket(type, new byte[] { 1 }), out byte[] frame), Is.True);
        Assert.That(NgoGameplayRelayPolicy.CanBeLost(frame), Is.EqualTo(expected));
    }

    [Test]
    public void MovementUsesItsOwnChannelOnceItIsOpen()
    {
        mesh.Configure("room-a", 1, new[] { 1UL, 2UL });
        Open(2);
        byte[] movement = { (byte)GameplayPacketType.MovementSnapshot, 1 };
        byte[] combat = { (byte)GameplayPacketType.Combat, 1 };

        mesh.TrySendGameplayTo(2, movement);
        peers[2].MovementChannel.IsOpen = true;
        mesh.TrySendGameplayTo(2, movement);
        mesh.TrySendGameplayTo(2, combat);

        Assert.That(peers[2].CreatedChannels[0].SentCount, Is.EqualTo(2), "열리기 전의 이동과 전투");
        Assert.That(peers[2].MovementChannel.SentCount, Is.EqualTo(1));
        int received = 0;
        mesh.GameplayPayloadReceived += (_, _) => received++;
        peers[2].MovementChannel.RaiseMessage(movement);
        Assert.That(received, Is.EqualTo(1));
    }

    [Test]
    public void TheAnsweringSideAcceptsBothChannelsInAnyOrder()
    {
        mesh.Configure("room-a", 9, new[] { 2UL, 9UL });
        FakeRealtimeDataChannel movement = new FakeRealtimeDataChannel("movement-v1") { IsOpen = true };
        FakeRealtimeDataChannel gameplay = new FakeRealtimeDataChannel("gameplay-v1") { IsOpen = true };

        peers[2].RaiseDataChannel(movement);
        Assert.That(mesh.IsMeshOpen, Is.False);
        peers[2].RaiseDataChannel(gameplay);
        gameplay.RaiseOpened();

        Assert.That(mesh.IsMeshOpen, Is.True);
        Assert.That(mesh.TrySendGameplayTo(2, new byte[] { (byte)GameplayPacketType.MovementSnapshot }), Is.True);
        Assert.That(movement.SentCount, Is.EqualTo(1));
    }

    [Test]
    public void RelayedMovementIsThinnedPerRecipient()
    {
        RelayedMovementLimiter limiter = new RelayedMovementLimiter();
        int passed = 0;
        for (int i = 0; i < 50; i++)
            if (limiter.TryPass(2, i * 0.02f))
                passed++;

        Assert.That(passed, Is.EqualTo(25));
        Assert.That(limiter.TryPass(3, 0.98f), Is.True, "다른 상대는 따로 센다.");
    }

    private void Open(ulong peerId)
    {
        FakeRealtimeDataChannel channel = peers[peerId].CreatedChannels[0];
        channel.IsOpen = true;
        channel.RaiseOpened();
    }

    private static P2pConnectionAttempt CreateOpenAttempt(out FakeRealtimeDataChannel channel)
    {
        Assert.That(P2pSessionKey.TryCreate("room-a", 1, 2, out P2pSessionKey session, out string reason), Is.True, reason);
        FakeRealtimePeerConnection peer = new FakeRealtimePeerConnection();
        P2pConnectionAttempt attempt = new P2pConnectionAttempt(session, 1, peer, new P2pSignalInbox());
        attempt.Start(0f);
        channel = peer.CreatedChannels[0];
        channel.RaiseOpened();
        return attempt;
    }

    private static float Advance(P2pConnectionAttempt attempt, float from, float seconds)
    {
        int steps = Mathf.RoundToInt(seconds * 10f);
        for (int i = 1; i <= steps; i++)
            attempt.Tick(from + i * 0.1f);
        return from + steps * 0.1f;
    }

    private sealed class FakeGameplayRelay : IPeerGameplayRelay
    {
        public List<ulong> SentTo { get; } = new List<ulong>();
        public event Action<ulong, byte[]> PayloadReceived;

        public bool TrySend(ulong recipientId, byte[] payload)
        {
            SentTo.Add(recipientId);
            return true;
        }

        public void Raise(ulong senderId, byte[] payload) => PayloadReceived?.Invoke(senderId, payload);
    }
}
