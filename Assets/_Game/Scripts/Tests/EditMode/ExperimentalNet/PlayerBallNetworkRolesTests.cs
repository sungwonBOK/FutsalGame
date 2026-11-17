using NUnit.Framework;

public class PlayerBallNetworkRolesTests
{
    [Test]
    public void BeforeSpawn_ThePlayerActsOfflineAndIsTheLocalViewer()
    {
        PlayerBallNetworkRoles roles = PlayerBallNetworkRoles.Resolve(
            isSpawned: false, isServer: false, isOwner: false, isLocalHumanPlayer: false);

        Assert.That(roles.ForwardsActions, Is.False);
        Assert.That(roles.RefreshesRemoteSprint, Is.False);
        Assert.That(roles.UsesRemoteVelocity, Is.False);
        Assert.That(roles.IsLocalViewer, Is.True);
    }

    [Test]
    public void TheHostsOwnPlayer_ResolvesBallActionsLocally()
    {
        PlayerBallNetworkRoles roles = PlayerBallNetworkRoles.Resolve(
            isSpawned: true, isServer: true, isOwner: true, isLocalHumanPlayer: true);

        Assert.That(roles.ForwardsActions, Is.False);
        Assert.That(roles.RefreshesRemoteSprint, Is.False);
        Assert.That(roles.UsesRemoteVelocity, Is.False);
        Assert.That(roles.IsLocalViewer, Is.True);
    }

    [Test]
    public void AGuestsOwnPlayer_ForwardsBallActionsToTheHost()
    {
        PlayerBallNetworkRoles roles = PlayerBallNetworkRoles.Resolve(
            isSpawned: true, isServer: false, isOwner: true, isLocalHumanPlayer: true);

        Assert.That(roles.ForwardsActions, Is.True);
        Assert.That(roles.RefreshesRemoteSprint, Is.False);
        Assert.That(roles.UsesRemoteVelocity, Is.False);
        Assert.That(roles.IsLocalViewer, Is.True);
    }

    [Test]
    public void AGuestPlayerSeenOnTheHost_FollowsItsReplicatedSprintAndVelocity()
    {
        PlayerBallNetworkRoles roles = PlayerBallNetworkRoles.Resolve(
            isSpawned: true, isServer: true, isOwner: false, isLocalHumanPlayer: false);

        Assert.That(roles.ForwardsActions, Is.False);
        Assert.That(roles.RefreshesRemoteSprint, Is.True);
        Assert.That(roles.UsesRemoteVelocity, Is.True);
        Assert.That(roles.IsLocalViewer, Is.False);
    }

    [Test]
    public void AnAiOwnedByTheHost_ResolvesLocallyButIsNotTheViewer()
    {
        PlayerBallNetworkRoles roles = PlayerBallNetworkRoles.Resolve(
            isSpawned: true, isServer: true, isOwner: true, isLocalHumanPlayer: false);

        Assert.That(roles.ForwardsActions, Is.False);
        Assert.That(roles.RefreshesRemoteSprint, Is.False);
        Assert.That(roles.UsesRemoteVelocity, Is.False);
        Assert.That(roles.IsLocalViewer, Is.False);
    }

    [Test]
    public void AnotherPlayerSeenOnAGuest_NeitherForwardsNorRefreshes()
    {
        PlayerBallNetworkRoles roles = PlayerBallNetworkRoles.Resolve(
            isSpawned: true, isServer: false, isOwner: false, isLocalHumanPlayer: false);

        Assert.That(roles.ForwardsActions, Is.False);
        Assert.That(roles.RefreshesRemoteSprint, Is.False);
        Assert.That(roles.UsesRemoteVelocity, Is.True);
        Assert.That(roles.IsLocalViewer, Is.False);
    }
}
