using NUnit.Framework;

public class CombatRoutePolicyTests
{
    [Test]
    public void Offline_ResolvesHereAndPlaysLocallyWithoutBroadcast()
    {
        CombatRouteInputs offline = CombatRouteInputs.Offline;

        Assert.That(CombatRoutePolicy.Select(offline), Is.EqualTo(CombatRoute.ResolveHere));
        Assert.That(CombatRoutePolicy.PlaysActionPresentationLocally(offline), Is.True);
        Assert.That(CombatRoutePolicy.BroadcastsActionPresentation(offline), Is.False);
        Assert.That(CombatRoutePolicy.CanResolveHits(offline), Is.True);
    }

    [TestCase(false, TestName = "DirectPeerReady_Guest_SendsToDefender")]
    [TestCase(true, TestName = "DirectPeerReady_Host_SendsToDefender")]
    public void DirectPeerReady_SendsToDefenderAndLeavesNoLocalHitAuthority(bool isServer)
    {
        CombatRouteInputs inputs = new CombatRouteInputs(networked: true, isOwner: true, isServer: isServer, directPeerReady: true);

        Assert.That(CombatRoutePolicy.Select(inputs), Is.EqualTo(CombatRoute.DirectPeer));
        Assert.That(CombatRoutePolicy.CanResolveHits(inputs), Is.False);
    }

    [Test]
    public void GuestOwnerWithoutDirectPeer_ForwardsToHostAndPlaysOnlyItsOwnMotion()
    {
        CombatRouteInputs guest = new CombatRouteInputs(networked: true, isOwner: true, isServer: false, directPeerReady: false);

        Assert.That(CombatRoutePolicy.Select(guest), Is.EqualTo(CombatRoute.ForwardToHost));
        Assert.That(CombatRoutePolicy.PlaysActionPresentationLocally(guest), Is.True);
        Assert.That(CombatRoutePolicy.BroadcastsActionPresentation(guest), Is.False);
        Assert.That(CombatRoutePolicy.CanResolveHits(guest), Is.False);
    }

    [Test]
    public void HostOwnPlayerWithoutDirectPeer_ResolvesHerePlaysLocallyAndBroadcasts()
    {
        CombatRouteInputs host = new CombatRouteInputs(networked: true, isOwner: true, isServer: true, directPeerReady: false);

        Assert.That(CombatRoutePolicy.Select(host), Is.EqualTo(CombatRoute.ResolveHere));
        Assert.That(CombatRoutePolicy.PlaysActionPresentationLocally(host), Is.True);
        Assert.That(CombatRoutePolicy.BroadcastsActionPresentation(host), Is.True);
        Assert.That(CombatRoutePolicy.CanResolveHits(host), Is.True);
    }

    [Test]
    public void HostRunningAGuestRequest_ResolvesHereAndBroadcastsWithoutAnExtraLocalMotion()
    {
        CombatRouteInputs proxy = new CombatRouteInputs(networked: true, isOwner: false, isServer: true, directPeerReady: false);

        Assert.That(CombatRoutePolicy.Select(proxy), Is.EqualTo(CombatRoute.ResolveHere));
        Assert.That(CombatRoutePolicy.PlaysActionPresentationLocally(proxy), Is.False);
        Assert.That(CombatRoutePolicy.BroadcastsActionPresentation(proxy), Is.True);
        Assert.That(CombatRoutePolicy.CanResolveHits(proxy), Is.True);
    }
}
