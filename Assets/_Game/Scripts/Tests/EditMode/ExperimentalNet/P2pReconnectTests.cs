using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public sealed class P2pReconnectTests
{
    private readonly List<GameObject> gameObjects = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject gameObject in gameObjects)
            UnityEngine.Object.DestroyImmediate(gameObject);
        gameObjects.Clear();
    }

    [Test]
    public void AFailedPairReconnectsWhileTheRelayCarriesTheData()
    {
        Pair pair = new Pair(this);
        pair.FailFirstAttempt();
        float now = Time.realtimeSinceStartup;

        pair.Lower.Mesh.Tick(now + 1f);
        Assert.That(pair.Lower.Peers, Has.Count.EqualTo(1), "아직 다시 시도할 때가 아니다.");
        pair.Lower.Mesh.Tick(now + 2.5f);
        Assert.That(pair.Lower.Peers, Has.Count.EqualTo(2));
        Assert.That(pair.Lower.Mesh.IsMeshOpen, Is.True);
        pair.Lower.Mesh.TrySendGameplayTo(9, new byte[] { 1 });
        Assert.That(pair.Lower.Relay.SentCount, Is.EqualTo(1));

        pair.Negotiate(attempt: 1);
        Assert.That(pair.Higher.Peers, Has.Count.EqualTo(2), "상대도 새 제안을 받고 새로 시작한다.");
        pair.Open(attempt: 1);

        foreach (Side side in new[] { pair.Lower, pair.Higher })
        {
            Assert.That(side.Mesh.HasRelayedPeer, Is.False);
            Assert.That(side.Mesh.IsMeshOpen, Is.True);
        }
        pair.Lower.Mesh.TrySendGameplayTo(9, new byte[] { 1 });
        Assert.That(pair.Lower.Relay.SentCount, Is.EqualTo(1), "다시 직접 보낸다.");
    }

    [Test]
    public void OnlyTheOfferingSideStartsAReconnect()
    {
        Pair pair = new Pair(this);
        pair.FailFirstAttempt();

        pair.Higher.Mesh.Tick(Time.realtimeSinceStartup + 100f);

        Assert.That(pair.Higher.Peers, Has.Count.EqualTo(1));
    }

    [Test]
    public void ALateSignalFromTheFailedAttemptIsIgnored()
    {
        Pair pair = new Pair(this);
        pair.FailFirstAttempt();
        pair.Lower.Mesh.Tick(Time.realtimeSinceStartup + 2.5f);

        Assert.That(pair.Lower.Mesh.ReceiveSignal(Signal(9, 2, DirectP2pSignalKind.Answer, 0)), Is.False);

        Assert.That(pair.Lower.Peers[1].DisposeCount, Is.Zero);
    }

    [Test]
    public void ANewerOfferReplacesALinkThatStillLooksOpen()
    {
        Pair pair = new Pair(this);
        pair.Negotiate(attempt: 0);
        pair.Open(attempt: 0);

        Assert.That(pair.Higher.Mesh.ReceiveSignal(Signal(2, 9, DirectP2pSignalKind.Offer, 1)), Is.True);

        Assert.That(pair.Higher.Peers[0].DisposeCount, Is.EqualTo(1));
        Assert.That(pair.Higher.Peers, Has.Count.EqualTo(2));
        Assert.That(pair.Higher.Mesh.IsMeshOpen, Is.True, "새 연결이 열릴 때까지 방장을 거친다.");
    }

    [Test]
    public void RelayedDataSentBeforeSwitchingBackDoesNotEndTheNewLink()
    {
        Pair pair = new Pair(this);
        pair.FailFirstAttempt();
        pair.Lower.Mesh.Tick(Time.realtimeSinceStartup + 2.5f);
        pair.Lower.Relay.Raise(9, new byte[] { 1 });
        Assert.That(pair.Lower.Peers[1].DisposeCount, Is.Zero, "다시 연결하는 중");

        pair.Negotiate(attempt: 1);
        pair.Open(attempt: 1);
        pair.Lower.Relay.Raise(9, new byte[] { 1 });

        Assert.That(pair.Lower.Peers[1].DisposeCount, Is.Zero, "방금 다시 열림");
        Assert.That(pair.Lower.Mesh.HasRelayedPeer, Is.False);
    }

    [Test]
    public void AnEarlyOfferOfALaterAttemptIsUsedWhenTheParticipantAppears()
    {
        Side side = new Side(this, 9);
        side.Mesh.Configure("room-a", 9, new[] { 9UL });
        Assert.That(side.Mesh.ReceiveSignal(Signal(2, 9, DirectP2pSignalKind.Offer, 1)), Is.True);

        side.Mesh.Configure("room-a", 9, new[] { 2UL, 9UL });

        Assert.That(side.States[side.States.Count - 1], Is.EqualTo(P2pAttemptState.ApplyingOffer));
    }

    [Test]
    public void Schedule_WaitsLongerEachTimeAndGivesUp()
    {
        P2pReconnectSchedule schedule = new P2pReconnectSchedule();
        float now = 0f;
        float previousWait = 0f;
        for (int i = 0; i < P2pReconnectSchedule.MaxReconnects; i++)
        {
            schedule.Failed(2, now);
            float wait = WaitUntilDue(schedule, now);
            Assert.That(wait, Is.GreaterThan(previousWait));
            previousWait = wait;
            now += wait;
        }

        schedule.Failed(2, now);
        Assert.That(IsDue(schedule, now + 1000f), Is.False);
    }

    [Test]
    public void Schedule_CountsAgainAfterAStableLinkButNotAfterAShortOne()
    {
        P2pReconnectSchedule schedule = new P2pReconnectSchedule();
        schedule.Failed(2, 0f);
        schedule.Opened(2, wasRelayed: true, 3f);
        schedule.Failed(2, 4f);
        Assert.That(IsDue(schedule, 4f + 2f), Is.False, "금방 끊긴 연결은 더 오래 기다린다.");

        schedule.Opened(2, wasRelayed: true, 10f);
        schedule.Failed(2, 10f + P2pReconnectSchedule.StableSeconds);
        Assert.That(IsDue(schedule, 12f + P2pReconnectSchedule.StableSeconds), Is.True);
    }

    private static bool IsDue(P2pReconnectSchedule schedule, float now)
    {
        List<ulong> due = new List<ulong>();
        schedule.TakeDue(now, due);
        return due.Count > 0;
    }

    private static float WaitUntilDue(P2pReconnectSchedule schedule, float from)
    {
        for (int seconds = 1; seconds < 200; seconds++)
            if (IsDue(schedule, from + seconds))
                return seconds;
        Assert.Fail("다시 시도하지 않았다.");
        return 0f;
    }

    private static DirectP2pSignal Signal(ulong senderId, ulong recipientId, DirectP2pSignalKind kind, ushort attempt)
    {
        Assert.That(P2pSessionKey.TryCreate("room-a", senderId, recipientId, out P2pSessionKey session, out string reason, attempt), Is.True, reason);
        Assert.That(DirectP2pSignal.TryCreate(session, senderId, recipientId, kind, "sdp", out DirectP2pSignal signal, out reason), Is.True, reason);
        return signal;
    }

    /// <summary>서로의 신호를 바로 주고받는 두 사람(2번이 제안, 9번이 응답).</summary>
    private sealed class Pair
    {
        public readonly Side Lower;
        public readonly Side Higher;

        public Pair(P2pReconnectTests owner)
        {
            Lower = new Side(owner, 2);
            Higher = new Side(owner, 9);
            Lower.Mesh.SignalProduced += signal => Higher.Mesh.ReceiveSignal(signal);
            Higher.Mesh.SignalProduced += signal => Lower.Mesh.ReceiveSignal(signal);
            Lower.Mesh.Configure("room-a", 2, new[] { 2UL, 9UL });
            Higher.Mesh.Configure("room-a", 9, new[] { 2UL, 9UL });
        }

        public void FailFirstAttempt()
        {
            Lower.Peers[0].RaiseTransportState("failed");
            Higher.Peers[0].RaiseTransportState("failed");
        }

        public void Negotiate(int attempt)
        {
            Lower.Peers[attempt].CompleteCreateOffer("offer");
            Lower.Peers[attempt].CompleteSetLocal();
            Higher.Peers[attempt].CompleteSetRemote();
            Higher.Peers[attempt].CompleteCreateAnswer("answer");
            Higher.Peers[attempt].CompleteSetLocal();
            Lower.Peers[attempt].CompleteSetRemote();
        }

        public void Open(int attempt)
        {
            FakeRealtimeDataChannel received = new FakeRealtimeDataChannel("gameplay-v1") { IsOpen = true };
            Higher.Peers[attempt].RaiseDataChannel(received);
            received.RaiseOpened();
            Lower.Peers[attempt].CreatedChannels[0].IsOpen = true;
            Lower.Peers[attempt].CreatedChannels[0].RaiseOpened();
        }
    }

    private sealed class Side
    {
        public readonly P2pMeshController Mesh;
        public readonly CountingRelay Relay = new CountingRelay();
        public readonly List<FakeRealtimePeerConnection> Peers = new List<FakeRealtimePeerConnection>();
        public readonly List<P2pAttemptState> States = new List<P2pAttemptState>();

        public Side(P2pReconnectTests owner, ulong localPeerId)
        {
            GameObject gameObject = new GameObject("reconnect-test-" + localPeerId);
            owner.gameObjects.Add(gameObject);
            Mesh = gameObject.AddComponent<P2pMeshController>();
            Mesh.SetGameplayRelay(Relay);
            Mesh.PeerStateChanged += (_, state, _) => States.Add(state);
            Mesh.SetPeerConnectionFactory(_ =>
            {
                FakeRealtimePeerConnection peer = new FakeRealtimePeerConnection();
                Peers.Add(peer);
                return peer;
            });
        }
    }

    private sealed class CountingRelay : IPeerGameplayRelay
    {
        public int SentCount { get; private set; }
        public event Action<ulong, byte[]> PayloadReceived;

        public bool TrySend(ulong recipientId, byte[] payload)
        {
            SentCount++;
            return true;
        }

        public void Raise(ulong senderId, byte[] payload) => PayloadReceived?.Invoke(senderId, payload);
    }
}
