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
        Assert.That(LobbyStartGate.GetBlockReason(ReadyLanHost(isServer: false)), Is.EqualTo("방장이 시작하기를 기다리는 중입니다…"));
    }

    [Test]
    public void NothingStartsOutsideARoomOrOnceTheMatchIsRunning()
    {
        Assert.That(LobbyStartGate.GetBlockReason(ReadyLanHost(inRoom: false)), Is.EqualTo("방에 연결하는 중입니다…"));
        Assert.That(LobbyStartGate.GetBlockReason(ReadyLanHost(matchStarted: true)), Is.EqualTo("방에 연결하는 중입니다…"));
    }

    [TestCase(1, false)]
    [TestCase(0, true)]
    [TestCase(7, true)]
    public void ALanRoomNeedsAnotherPlayerAndNoRoomExceedsTheLimit(int connected, bool usesRelay)
    {
        Assert.That(
            LobbyStartGate.GetBlockReason(ReadyLanHost(connected: connected, usesRelay: usesRelay)),
            Is.EqualTo("다른 플레이어를 기다리는 중입니다…"));
    }

    [Test]
    public void AnOnlineHostWaitsUntilTheSessionAndNetworkAgreeOnThePlayerCount()
    {
        LobbyStartInputs inputs = ReadyLanHost(usesRelay: true, sessionPlayerCount: 3);

        Assert.That(LobbyStartGate.GetBlockReason(inputs), Is.EqualTo("플레이어가 들어오는 중입니다…"));
    }

    [Test]
    public void AConnectionProblemExplainsWhatToDoForEachRole()
    {
        Assert.That(LobbyStartGate.GetBlockReason(ReadyLanHost(hasConnectionProblem: true)),
            Is.EqualTo("LAN 직접 연결에 실패했습니다. 나간 뒤 온라인 방을 이용해 주세요."));
        Assert.That(LobbyStartGate.GetBlockReason(ReadyLanHost(usesRelay: true, hasConnectionProblem: true)),
            Is.EqualTo("경기 연결에 실패했습니다. 문제가 있는 플레이어가 다시 들어오거나 방을 새로 만들어 주세요."));
        Assert.That(LobbyStartGate.GetBlockReason(ReadyLanHost(usesRelay: true, isServer: false, hasConnectionProblem: true)),
            Is.EqualTo("경기 연결에 실패했습니다. 다시 연결을 눌러 주세요."));
    }

    [Test]
    public void TheHostWaitsUntilEveryPlayerHasATeam()
    {
        Assert.That(LobbyStartGate.GetBlockReason(ReadyLanHost(unassignedHumans: 1)), Is.EqualTo("모든 플레이어가 팀을 골라야 합니다."));
    }

    [Test]
    public void TheMatchWaitsForTheDirectConnectionAndThenForEveryoneToReadyUp()
    {
        Assert.That(LobbyStartGate.GetBlockReason(ReadyLanHost(gameplayReady: false)), Is.EqualTo("플레이어끼리 연결하는 중입니다…"));
        Assert.That(LobbyStartGate.GetBlockReason(ReadyLanHost(allReady: false)), Is.EqualTo("모두 준비를 마치면 시작할 수 있습니다."));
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
