using System.Collections.Generic;
using NUnit.Framework;

public sealed class NgoPeerSignalTransportPolicyTests
{
    [Test]
    public void ClientRoutesAddressedSetupSignalOnlyToHostControlPlane()
    {
        DirectP2pSignal signal = CreateSignal(senderId: 3, recipientId: 9);

        Assert.That(NgoPeerSignalTransportPolicy.TryResolveTransportRecipient(
            isHost: false,
            localPeerId: 3,
            hostPeerId: 0,
            signal,
            out ulong transportRecipient,
            out string reason), Is.True, reason);

        Assert.That(transportRecipient, Is.EqualTo(0));
    }

    [Test]
    public void HostForwardsUnchangedSignalOnlyWhenTransportSenderAndRecipientAreValid()
    {
        DirectP2pSignal signal = CreateSignal(senderId: 3, recipientId: 9);

        Assert.That(NgoPeerSignalTransportPolicy.CanHostForward(
            transportSenderId: 3,
            localHostId: 0,
            signal,
            activePeerIds: new[] { 0UL, 3UL, 9UL }), Is.True);
        Assert.That(NgoPeerSignalTransportPolicy.CanHostForward(
            transportSenderId: 4,
            localHostId: 0,
            signal,
            activePeerIds: new[] { 0UL, 3UL, 9UL }), Is.False);
        Assert.That(NgoPeerSignalTransportPolicy.CanHostForward(
            transportSenderId: 3,
            localHostId: 0,
            signal,
            activePeerIds: new[] { 0UL, 3UL }), Is.False);
    }

    [Test]
    public void StopGuard_SkipsUnregisterAfterNgoMessagingIsUnavailable()
    {
        Assert.That(NgoPeerSignalTransportPolicy.ShouldUnregister(isStarted: true, messagingAvailable: false), Is.False);
        Assert.That(NgoPeerSignalTransportPolicy.ShouldUnregister(isStarted: true, messagingAvailable: true), Is.True);
        Assert.That(NgoPeerSignalTransportPolicy.ShouldUnregister(isStarted: false, messagingAvailable: true), Is.False);
    }

    private static DirectP2pSignal CreateSignal(ulong senderId, ulong recipientId)
    {
        Assert.That(P2pSessionKey.TryCreate("room-a", senderId, recipientId, out P2pSessionKey session, out string sessionReason), Is.True, sessionReason);
        Assert.That(DirectP2pSignal.TryCreate(session, senderId, recipientId, DirectP2pSignalKind.Offer, "offer", out DirectP2pSignal signal, out string signalReason), Is.True, signalReason);
        return signal;
    }
}
