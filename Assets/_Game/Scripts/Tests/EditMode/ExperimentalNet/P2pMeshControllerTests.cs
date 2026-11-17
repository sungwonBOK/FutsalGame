using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public sealed class P2pMeshControllerTests
{
    [Test]
    public void Requirements_ZeroRemotePeersAreOpenAndSixParticipantsRequireFiveLinks()
    {
        Assert.That(P2pMeshRequirements.RequiredPeerCount(1, new[] { 1UL }), Is.EqualTo(0));
        Assert.That(P2pMeshRequirements.IsOpen(1, new[] { 1UL }, new ulong[0]), Is.True);
        Assert.That(P2pMeshRequirements.RequiredPeerCount(1, new[] { 1UL, 2UL, 3UL, 4UL, 5UL, 6UL }), Is.EqualTo(5));
        Assert.That(P2pMeshRequirements.IsOpen(1, new[] { 1UL, 2UL, 3UL, 4UL, 5UL, 6UL }, new[] { 2UL, 3UL, 4UL, 5UL }), Is.False);
        Assert.That(P2pMeshRequirements.IsOpen(1, new[] { 1UL, 2UL, 3UL, 4UL, 5UL, 6UL }, new[] { 2UL, 3UL, 4UL, 5UL, 6UL }), Is.True);
    }

    [Test]
    public void Requirements_RemovingParticipantRemovesItsRequiredLink()
    {
        Assert.That(P2pMeshRequirements.IsOpen(1, new[] { 1UL, 2UL, 3UL }, new[] { 2UL }), Is.False);
        Assert.That(P2pMeshRequirements.IsOpen(1, new[] { 1UL, 2UL }, new[] { 2UL }), Is.True);
    }

    [Test]
    public void Configure_CreatesOneAttemptPerRemoteAndOpensOnlyAfterAllChannelsOpen()
    {
        GameObject gameObject = new GameObject("mesh-test");
        try
        {
            P2pMeshController controller = gameObject.AddComponent<P2pMeshController>();
            List<FakeRealtimePeerConnection> peers = new List<FakeRealtimePeerConnection>();
            controller.SetPeerConnectionFactory(_ =>
            {
                FakeRealtimePeerConnection peer = new FakeRealtimePeerConnection();
                peers.Add(peer);
                return peer;
            });

            controller.Configure("room-a", 1, new[] { 1UL, 2UL, 3UL });

            Assert.That(peers, Has.Count.EqualTo(2));
            Assert.That(peers[0].CreatedChannelLabels, Is.EqualTo(new[] { "gameplay-v1" }));
            Assert.That(peers[1].CreatedChannelLabels, Is.EqualTo(new[] { "gameplay-v1" }));
            Assert.That(controller.IsMeshOpen, Is.False);

            bool readyDuringPeerEvent = false;
            controller.PeerStateChanged += (_, state, _) =>
            {
                if (state == P2pAttemptState.Open)
                    readyDuringPeerEvent = controller.IsMeshOpen;
            };

            peers[0].CreatedChannels[0].RaiseOpened();
            Assert.That(controller.IsMeshOpen, Is.False);
            peers[1].CreatedChannels[0].RaiseOpened();
            Assert.That(controller.IsMeshOpen, Is.True);
            Assert.That(readyDuringPeerEvent, Is.True);
        }
        finally
        {
            Object.DestroyImmediate(gameObject);
        }
    }

    [Test]
    public void Configure_KeepsSurvivingLinksWhenParticipantsChange()
    {
        GameObject gameObject = new GameObject("mesh-test");
        try
        {
            P2pMeshController controller = gameObject.AddComponent<P2pMeshController>();
            Dictionary<ulong, FakeRealtimePeerConnection> peers = new Dictionary<ulong, FakeRealtimePeerConnection>();
            controller.SetPeerConnectionFactory(peerId =>
            {
                FakeRealtimePeerConnection peer = new FakeRealtimePeerConnection();
                peers.Add(peerId, peer);
                return peer;
            });
            controller.Configure("room-a", 1, new[] { 1UL, 2UL });
            peers[2].CreatedChannels[0].RaiseOpened();

            controller.Configure("room-a", 1, new[] { 1UL, 2UL, 3UL });
            Assert.That(controller.IsMeshOpen, Is.False);
            Assert.That(controller.TryGetOpenLink(2, out _), Is.True);

            controller.Configure("room-a", 1, new[] { 1UL, 2UL });
            Assert.That(controller.IsMeshOpen, Is.True);
            Assert.That(peers[2].DisposeCount, Is.Zero);
            Assert.That(peers[3].DisposeCount, Is.EqualTo(1));
        }
        finally
        {
            Object.DestroyImmediate(gameObject);
        }
    }

    [Test]
    public void ReceiveSignal_RejectsWrongSession()
    {
        GameObject gameObject = new GameObject("mesh-test");
        try
        {
            P2pMeshController controller = gameObject.AddComponent<P2pMeshController>();
            controller.SetPeerConnectionFactory(_ => new FakeRealtimePeerConnection());
            controller.Configure("room-a", 1, new[] { 1UL, 2UL });
            Assert.That(P2pSessionKey.TryCreate("other-room", 1, 2, out P2pSessionKey wrongSession, out string reason), Is.True, reason);
            Assert.That(DirectP2pSignal.TryCreate(wrongSession, 2, 1, DirectP2pSignalKind.Candidate, "candidate", out DirectP2pSignal signal, out string signalReason), Is.True, signalReason);

            Assert.That(controller.ReceiveSignal(signal), Is.False);
        }
        finally
        {
            Object.DestroyImmediate(gameObject);
        }
    }

    [Test]
    public void ReceiveSignal_KeepsAnEarlyOfferUntilTheParticipantIsKnown()
    {
        GameObject gameObject = new GameObject("mesh-test");
        try
        {
            P2pMeshController controller = gameObject.AddComponent<P2pMeshController>();
            P2pAttemptState state = P2pAttemptState.Idle;
            controller.SetPeerConnectionFactory(_ => new FakeRealtimePeerConnection());
            controller.PeerStateChanged += (_, next, _) => state = next;
            controller.Configure("room-a", 9, new[] { 9UL });
            Assert.That(P2pSessionKey.TryCreate("room-a", 2, 9, out P2pSessionKey session, out _), Is.True);
            Assert.That(DirectP2pSignal.TryCreate(session, 2, 9, DirectP2pSignalKind.Offer, "early-offer", out DirectP2pSignal offer, out _), Is.True);

            Assert.That(controller.ReceiveSignal(offer), Is.True);
            controller.Configure("room-a", 9, new[] { 2UL, 9UL });

            Assert.That(state, Is.EqualTo(P2pAttemptState.ApplyingOffer));
        }
        finally
        {
            Object.DestroyImmediate(gameObject);
        }
    }
}
