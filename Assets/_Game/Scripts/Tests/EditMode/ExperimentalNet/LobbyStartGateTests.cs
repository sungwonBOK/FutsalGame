using NUnit.Framework;

public sealed class LobbyStartGateTests
{
    [Test]
    public void AHostWithEveryoneConnectedOnATeamAndReadyCanStart()
    {
        Assert.That(LobbyStartGate.GetBlockReason(ReadyLanHost()), Is.Empty);
    }

    [Test]
    public void AGuestWithEverythingReadyWaitsForTheHost()
    {
        Assert.That(LobbyStartGate.GetBlockReason(ReadyLanHost(isServer: false)), Is.EqualTo("Waiting for the host to start…"));
    }

    [Test]
    public void NothingStartsOutsideARoomOrOnceTheMatchIsRunning()
    {
        Assert.That(LobbyStartGate.GetBlockReason(ReadyLanHost(inRoom: false)), Is.EqualTo("Waiting for the room connection…"));
        Assert.That(LobbyStartGate.GetBlockReason(ReadyLanHost(matchStarted: true)), Is.EqualTo("Waiting for the room connection…"));
    }

    [TestCase(1, false)]
    [TestCase(0, true)]
    [TestCase(7, true)]
    public void ALanRoomNeedsAnotherPlayerAndNoRoomExceedsTheLimit(int connected, bool usesRelay)
    {
        Assert.That(
            LobbyStartGate.GetBlockReason(ReadyLanHost(connected: connected, usesRelay: usesRelay)),
            Is.EqualTo("Waiting for another player…"));
    }

    [Test]
    public void AnOnlineHostWaitsUntilTheSessionAndNetworkAgreeOnThePlayerCount()
    {
        LobbyStartInputs inputs = ReadyLanHost(usesRelay: true, sessionPlayerCount: 3);

        Assert.That(LobbyStartGate.GetBlockReason(inputs), Is.EqualTo("Waiting for players to finish joining…"));
    }

    [Test]
    public void AConnectionProblemExplainsWhatToDoForEachRole()
    {
        Assert.That(LobbyStartGate.GetBlockReason(ReadyLanHost(hasConnectionProblem: true)),
            Is.EqualTo("Direct LAN connection failed. Leave and use Online Play to allow relaying."));
        Assert.That(LobbyStartGate.GetBlockReason(ReadyLanHost(usesRelay: true, hasConnectionProblem: true)),
            Is.EqualTo("Match connection failed. Ask the affected player to rejoin, or create a new room."));
        Assert.That(LobbyStartGate.GetBlockReason(ReadyLanHost(usesRelay: true, isServer: false, hasConnectionProblem: true)),
            Is.EqualTo("Match connection failed. Reconnect to the room and try again."));
    }

    [Test]
    public void TheHostWaitsUntilEveryPlayerHasATeam()
    {
        Assert.That(LobbyStartGate.GetBlockReason(ReadyLanHost(unassignedHumans: 1)), Is.EqualTo("Every player needs a team."));
    }

    [Test]
    public void TheMatchWaitsForTheDirectConnectionAndThenForEveryoneToReadyUp()
    {
        Assert.That(LobbyStartGate.GetBlockReason(ReadyLanHost(gameplayReady: false)), Is.EqualTo("Connecting players for the match…"));
        Assert.That(LobbyStartGate.GetBlockReason(ReadyLanHost(allReady: false)), Is.EqualTo("Waiting for players to ready up…"));
    }

    [Test]
    public void ASoloOnlineRoomStartsWithoutTheDirectConnectionOrReadyUp()
    {
        LobbyStartInputs inputs = ReadyLanHost(connected: 1, usesRelay: true, sessionPlayerCount: 1, gameplayReady: false, allReady: false);

        Assert.That(LobbyStartGate.GetBlockReason(inputs), Is.Empty);
        Assert.That(LobbyStartGate.NeedsReady(true, 1, usesRelaySession: true), Is.False);
        Assert.That(LobbyStartGate.NeedsReady(true, 2, usesRelaySession: true), Is.True);
        Assert.That(LobbyStartGate.NeedsReady(false, 2, usesRelaySession: true), Is.False);
    }

    [Test]
    public void AFailedPeerIsAConnectionProblemRightAway()
    {
        Assert.That(LobbyStartGate.HasConnectionProblem(
            inRoom: true, matchPlaying: false, needsReady: true, hasFailedPeer: true, gameplayReady: false, pendingSeconds: 0), Is.True);
    }

    [TestCase(19.9, false)]
    [TestCase(20.0, true)]
    public void AConnectionThatStaysPendingBecomesAProblemAfterTheTimeout(double pendingSeconds, bool expected)
    {
        Assert.That(LobbyStartGate.HasConnectionProblem(
            inRoom: true, matchPlaying: false, needsReady: true, hasFailedPeer: false, gameplayReady: false, pendingSeconds), Is.EqualTo(expected));
    }

    [TestCase(false, false, true)]
    [TestCase(true, true, true)]
    [TestCase(true, false, false)]
    public void ThereIsNoConnectionProblemOutsideTheLobbyOrWhenNoDirectLinkIsNeeded(bool inRoom, bool matchPlaying, bool needsReady)
    {
        Assert.That(LobbyStartGate.HasConnectionProblem(
            inRoom, matchPlaying, needsReady, hasFailedPeer: true, gameplayReady: false, pendingSeconds: 60), Is.False);
    }

    private static LobbyStartInputs ReadyLanHost(
        bool inRoom = true,
        bool matchStarted = false,
        int connected = 2,
        bool usesRelay = false,
        bool isServer = true,
        int sessionPlayerCount = LobbyStartInputs.NoSession,
        bool hasConnectionProblem = false,
        int unassignedHumans = 0,
        bool gameplayReady = true,
        bool allReady = true)
    {
        return new LobbyStartInputs(
            inRoom, matchStarted, connected, usesRelay, isServer, sessionPlayerCount,
            hasConnectionProblem, unassignedHumans, gameplayReady, allReady);
    }
}
