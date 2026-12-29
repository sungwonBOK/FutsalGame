using System.Collections.Generic;
using NUnit.Framework;

public sealed class P2pConnectionAttemptTests
{
    [Test]
    public void Start_LowerPeerCreatesExactlyOneGameplayChannelAndEmitsOffer()
    {
        P2pConnectionAttempt attempt = CreateAttempt(2, 9, out FakeRealtimePeerConnection peer);
        List<DirectP2pSignal> produced = new List<DirectP2pSignal>();
        attempt.SignalProduced += produced.Add;

        attempt.Start(0f);
        peer.CompleteCreateOffer("offer-sdp");
        peer.CompleteSetLocal();

        Assert.That(peer.CreatedChannelLabels, Is.EqualTo(new[] { "gameplay-v1" }));
        Assert.That(produced, Has.Count.EqualTo(1));
        Assert.That(produced[0].Kind, Is.EqualTo(DirectP2pSignalKind.Offer));
        Assert.That(produced[0].SenderId, Is.EqualTo(2));
        Assert.That(produced[0].RecipientId, Is.EqualTo(9));
        Assert.That(attempt.State, Is.EqualTo(P2pAttemptState.Connecting));
    }

    [Test]
    public void Receive_UpperPeerConvertsRemoteOfferIntoLocalAnswer()
    {
        P2pConnectionAttempt attempt = CreateAttempt(9, 2, out FakeRealtimePeerConnection peer);
        List<DirectP2pSignal> produced = new List<DirectP2pSignal>();
        attempt.SignalProduced += produced.Add;
        attempt.Start(0f);

        Assert.That(attempt.Receive(CreateSignal(2, 9, DirectP2pSignalKind.Offer, "remote-offer"), 1f), Is.True);
        peer.CompleteSetRemote();
        peer.CompleteCreateAnswer("local-answer");
        peer.CompleteSetLocal();

        Assert.That(produced, Has.Count.EqualTo(1));
        Assert.That(produced[0].Kind, Is.EqualTo(DirectP2pSignalKind.Answer));
        Assert.That(produced[0].SenderId, Is.EqualTo(9));
        Assert.That(produced[0].RecipientId, Is.EqualTo(2));
        Assert.That(attempt.State, Is.EqualTo(P2pAttemptState.Connecting));
    }

    [Test]
    public void Receive_CandidateBeforeOfferIsAppliedAfterRemoteDescription()
    {
        P2pConnectionAttempt attempt = CreateAttempt(9, 2, out FakeRealtimePeerConnection peer);
        attempt.Start(0f);

        Assert.That(attempt.Receive(CreateSignal(2, 9, DirectP2pSignalKind.Candidate, "candidate-1"), 1f), Is.True);
        Assert.That(attempt.Receive(CreateSignal(2, 9, DirectP2pSignalKind.Offer, "remote-offer"), 2f), Is.True);
        peer.CompleteSetRemote();

        Assert.That(peer.AddedCandidates, Is.EqualTo(new[] { "candidate-1" }));
    }

    [Test]
    public void OneUnusableCandidateDoesNotEndTheAttempt()
    {
        P2pConnectionAttempt attempt = CreateAttempt(9, 2, out FakeRealtimePeerConnection peer);
        List<DirectP2pSignal> produced = new List<DirectP2pSignal>();
        attempt.SignalProduced += produced.Add;
        peer.RejectedCandidate = "bad typ host";
        attempt.Start(0f);
        attempt.Receive(CreateSignal(2, 9, DirectP2pSignalKind.Candidate, "bad typ host"), 1f);
        attempt.Receive(CreateSignal(2, 9, DirectP2pSignalKind.Offer, "remote-offer"), 1f);
        peer.CompleteSetRemote();

        Assert.That(attempt.Receive(CreateSignal(2, 9, DirectP2pSignalKind.Candidate, "bad typ host"), 1f), Is.True);
        Assert.That(attempt.Receive(CreateSignal(2, 9, DirectP2pSignalKind.Candidate, "good typ srflx"), 1f), Is.True);
        peer.RaiseCandidate(string.Empty);
        peer.RaiseCandidate("mine typ host");

        Assert.That(attempt.State, Is.EqualTo(P2pAttemptState.CreatingAnswer));
        Assert.That(peer.AddedCandidates, Is.EqualTo(new[] { "good typ srflx" }));
        Assert.That(produced, Has.Count.EqualTo(1));
        Assert.That(attempt.CandidateSummary, Is.EqualTo(
            "local(host=1 public=0 turn=0 rejected=0) remote(host=2 public=1 turn=0 rejected=2)"));
    }

    [Test]
    public void Start_DrainsAnEarlyRemoteOfferFromTheMatchingInboxSession()
    {
        Assert.That(P2pSessionKey.TryCreate("room-a", 2, 9, out P2pSessionKey session, out string sessionReason), Is.True, sessionReason);
        P2pSignalInbox inbox = new P2pSignalInbox();
        Assert.That(DirectP2pSignal.TryCreate(session, 2, 9, DirectP2pSignalKind.Offer, "early-offer", out DirectP2pSignal offer, out string signalReason), Is.True, signalReason);
        Assert.That(inbox.TryStore(offer, out string storeReason), Is.True, storeReason);
        P2pConnectionAttempt attempt = new P2pConnectionAttempt(session, 9, new FakeRealtimePeerConnection(), inbox);

        attempt.Start(0f);

        Assert.That(attempt.State, Is.EqualTo(P2pAttemptState.ApplyingOffer));
    }

    [Test]
    public void Tick_FailsOneUncompletedOperationAfterFifteenSeconds()
    {
        P2pConnectionAttempt attempt = CreateAttempt(2, 9, out _);

        attempt.Start(0f);
        attempt.Tick(15.01f);

        Assert.That(attempt.State, Is.EqualTo(P2pAttemptState.Failed));
    }

    [Test]
    public void Tick_GivesEachSequentialWebRtcOperationItsOwnFifteenSecondDeadline()
    {
        P2pConnectionAttempt attempt = CreateAttempt(2, 9, out FakeRealtimePeerConnection peer);
        attempt.Start(0f);
        attempt.Tick(14.9f);
        peer.CompleteCreateOffer("offer-sdp");

        attempt.Tick(15.1f);

        Assert.That(attempt.State, Is.EqualTo(P2pAttemptState.ApplyingOffer));
    }

    [Test]
    public void Tick_FailsAConnectionThatNeverReceivesAnOffer()
    {
        P2pConnectionAttempt attempt = CreateAttempt(9, 2, out _);

        attempt.Start(0f);
        attempt.Tick(15.01f);

        Assert.That(attempt.State, Is.EqualTo(P2pAttemptState.Failed));
    }

    [Test]
    public void Tick_WaitsForTheCurrentIceAttemptAfterAnAnswer()
    {
        P2pConnectionAttempt attempt = CreateAttempt(2, 9, out FakeRealtimePeerConnection peer);
        P2pDiagnosticEvent failure = default;
        attempt.StateChanged += (state, diagnostic) =>
        {
            if (state == P2pAttemptState.Failed)
                failure = diagnostic;
        };
        attempt.Start(0f);
        peer.CompleteCreateOffer("offer-sdp");
        peer.CompleteSetLocal();
        attempt.Receive(CreateSignal(9, 2, DirectP2pSignalKind.Answer, "answer-sdp"), 14f);
        peer.CompleteSetRemote();

        attempt.Tick(20f);
        Assert.That(attempt.State, Is.EqualTo(P2pAttemptState.Connecting));

        attempt.Tick(29.01f);
        Assert.That(attempt.State, Is.EqualTo(P2pAttemptState.Failed));
        Assert.That(failure.Operation, Is.EqualTo("opening channel"));
    }

    [Test]
    public void Tick_OpensAnAlreadyOpenDataChannelWhenItsCallbackWasMissed()
    {
        P2pConnectionAttempt attempt = CreateAttempt(9, 2, out FakeRealtimePeerConnection peer);
        attempt.Start(0f);
        attempt.Receive(CreateSignal(2, 9, DirectP2pSignalKind.Offer, "offer-sdp"), 1f);
        peer.CompleteSetRemote();
        peer.CompleteCreateAnswer("answer-sdp");
        peer.CompleteSetLocal();
        peer.RaiseDataChannel(new FakeRealtimeDataChannel("gameplay-v1") { IsOpen = true });

        attempt.Tick(2f);

        Assert.That(attempt.State, Is.EqualTo(P2pAttemptState.Open));
    }

    [Test]
    public void CreateOfferFailure_TransitionsExactlyOnceToFailedWithoutSdpInDiagnostic()
    {
        P2pConnectionAttempt attempt = CreateAttempt(2, 9, out FakeRealtimePeerConnection peer);
        List<P2pDiagnosticEvent> diagnostics = new List<P2pDiagnosticEvent>();
        attempt.StateChanged += (_, diagnostic) => diagnostics.Add(diagnostic);

        attempt.Start(0f);
        peer.FailCreateOffer("provider failure");

        Assert.That(attempt.State, Is.EqualTo(P2pAttemptState.Failed));
        Assert.That(diagnostics, Has.Count.EqualTo(2));
        Assert.That(diagnostics[1].ToString(), Does.Not.Contain("provider failure"));
    }

    [Test]
    public void Stop_IsIdempotentAndDisposesPeerOnce()
    {
        P2pConnectionAttempt attempt = CreateAttempt(2, 9, out FakeRealtimePeerConnection peer);
        attempt.Start(0f);

        attempt.Stop("user closed");
        attempt.Stop("user closed again");

        Assert.That(attempt.State, Is.EqualTo(P2pAttemptState.Closed));
        Assert.That(peer.DisposeCount, Is.EqualTo(1));
    }

    private static P2pConnectionAttempt CreateAttempt(ulong localPeerId, ulong remotePeerId, out FakeRealtimePeerConnection peer)
    {
        Assert.That(P2pSessionKey.TryCreate("room-a", localPeerId, remotePeerId, out P2pSessionKey session, out string reason), Is.True, reason);
        peer = new FakeRealtimePeerConnection();
        return new P2pConnectionAttempt(session, localPeerId, peer, new P2pSignalInbox());
    }

    private static DirectP2pSignal CreateSignal(ulong senderId, ulong recipientId, DirectP2pSignalKind kind, string payload)
    {
        Assert.That(P2pSessionKey.TryCreate("room-a", senderId, recipientId, out P2pSessionKey session, out string sessionReason), Is.True, sessionReason);
        Assert.That(DirectP2pSignal.TryCreate(session, senderId, recipientId, kind, payload, out DirectP2pSignal signal, out string signalReason), Is.True, signalReason);
        return signal;
    }
}
