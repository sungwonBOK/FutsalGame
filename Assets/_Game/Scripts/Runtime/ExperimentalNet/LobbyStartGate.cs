/// <summary>경기 시작 조건을 판단하기 위한 방 상태 스냅숏.</summary>
public readonly struct LobbyStartInputs
{
    /// <summary>MPS 세션이 없을 때(LAN 방)의 <see cref="SessionPlayerCount"/> 값.</summary>
    public const int NoSession = -1;

    public bool InRoom { get; }
    public bool MatchStarted { get; }
    public int ConnectedPlayers { get; }
    public bool UsesRelaySession { get; }
    public bool IsServer { get; }
    public int SessionPlayerCount { get; }
    public bool HasConnectionProblem { get; }
    public int UnassignedHumans { get; }
    public bool GameplayConnectionReady { get; }
    public bool AllParticipantsGameReady { get; }

    public LobbyStartInputs(
        bool inRoom,
        bool matchStarted,
        int connectedPlayers,
        bool usesRelaySession,
        bool isServer,
        int sessionPlayerCount,
        bool hasConnectionProblem,
        int unassignedHumans,
        bool gameplayConnectionReady,
        bool allParticipantsGameReady)
    {
        InRoom = inRoom;
        MatchStarted = matchStarted;
        ConnectedPlayers = connectedPlayers;
        UsesRelaySession = usesRelaySession;
        IsServer = isServer;
        SessionPlayerCount = sessionPlayerCount;
        HasConnectionProblem = hasConnectionProblem;
        UnassignedHumans = unassignedHumans;
        GameplayConnectionReady = gameplayConnectionReady;
        AllParticipantsGameReady = allParticipantsGameReady;
    }
}

/// <summary>
/// 온라인 방의 경기 시작 조건. 막힌 이유를 화면에 보여 줄 문구로 돌려주고, 시작할 수 있으면 빈 문자열이다.
/// 이유의 우선순위가 곧 사용자가 해결해야 할 순서다.
/// </summary>
public static class LobbyStartGate
{
    public const double ConnectionTimeoutSeconds = 20;

    public static string GetBlockReason(in LobbyStartInputs inputs)
    {
        if (!inputs.InRoom || inputs.MatchStarted)
            return "방에 연결하는 중입니다…";
        if (!P2pPlayerCountPolicy.IsSupported(inputs.ConnectedPlayers) || (!inputs.UsesRelaySession && inputs.ConnectedPlayers < 2))
            return "다른 플레이어를 기다리는 중입니다…";
        if (inputs.IsServer && inputs.SessionPlayerCount != LobbyStartInputs.NoSession
            && inputs.SessionPlayerCount != inputs.ConnectedPlayers)
            return "플레이어가 들어오는 중입니다…";
        if (inputs.HasConnectionProblem)
        {
            if (!inputs.UsesRelaySession)
                return "LAN 직접 연결에 실패했습니다. 나간 뒤 온라인 방을 이용해 주세요.";
            return inputs.IsServer ? "경기 연결에 실패했습니다. 문제가 있는 플레이어가 다시 들어오거나 방을 새로 만들어 주세요."
                : "경기 연결에 실패했습니다. 다시 연결을 눌러 주세요.";
        }
        if (inputs.IsServer && inputs.UnassignedHumans != 0)
            return "모든 플레이어가 팀을 골라야 합니다.";
        if (!NeedsReady(inputs.InRoom, inputs.ConnectedPlayers, inputs.UsesRelaySession))
            return string.Empty;
        if (!inputs.GameplayConnectionReady)
            return "플레이어끼리 연결하는 중입니다…";
        if (!inputs.AllParticipantsGameReady)
            return "모두 준비를 마치면 시작할 수 있습니다.";
        return inputs.IsServer ? string.Empty : "방장이 시작하기를 기다리는 중입니다…";
    }

    /// <summary>직접 P2P 연결과 준비 표시가 있어야 시작할 수 있는지. 혼자인 온라인 방은 필요 없다.</summary>
    public static bool NeedsReady(bool inRoom, int connectedPlayers, bool usesRelaySession) =>
        inRoom && !P2pPlayerCountPolicy.CanStartWithoutDirectP2p(connectedPlayers, usesRelaySession);

    /// <summary>
    /// 로비에서 직접 연결에 문제가 있는지. 실패한 피어가 있으면 바로, 연결이 열리지 않은 채
    /// <see cref="ConnectionTimeoutSeconds"/>가 지나도 문제로 본다.
    /// </summary>
    public static bool HasConnectionProblem(
        bool inRoom,
        bool matchPlaying,
        bool needsReady,
        bool hasFailedPeer,
        bool gameplayReady,
        double pendingSeconds)
    {
        return inRoom && !matchPlaying && needsReady
            && (hasFailedPeer || (!gameplayReady && pendingSeconds >= ConnectionTimeoutSeconds));
    }
}
