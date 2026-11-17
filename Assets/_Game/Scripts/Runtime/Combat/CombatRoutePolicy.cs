/// <summary>전투 동작을 어디서 판정할지.</summary>
public enum CombatRoute
{
    /// <summary>이 프로세스가 대상 탐색과 피격 판정을 한다.</summary>
    ResolveHere,
    /// <summary>게스트가 호스트에 동작을 요청하고 판정을 맡긴다.</summary>
    ForwardToHost,
    /// <summary>직접 P2P 채널로 방어자에게 판정을 맡긴다.</summary>
    DirectPeer,
}

/// <summary>경로 선택에 필요한, 동작 시점의 선수 네트워크 상태.</summary>
public readonly struct CombatRouteInputs
{
    public readonly bool Networked;
    public readonly bool IsOwner;
    public readonly bool IsServer;
    public readonly bool DirectPeerReady;

    public CombatRouteInputs(bool networked, bool isOwner, bool isServer, bool directPeerReady)
    {
        Networked = networked;
        IsOwner = isOwner;
        IsServer = isServer;
        DirectPeerReady = directPeerReady;
    }

    public static CombatRouteInputs Offline => new CombatRouteInputs(false, false, false, false);
}

/// <summary>
/// 전투 동작의 판정 경로와 연출 책임을 정하는 순수 규칙.
/// 경기 도중 P2P 준비 상태가 바뀔 수 있으므로 동작마다 다시 평가한다.
/// </summary>
public static class CombatRoutePolicy
{
    public static CombatRoute Select(in CombatRouteInputs s)
    {
        // 현재 동작 유지: P2P 준비 여부를 소유자·서버 확인보다 먼저 본다.
        if (s.DirectPeerReady)
            return CombatRoute.DirectPeer;
        if (s.Networked && s.IsOwner && !s.IsServer)
            return CombatRoute.ForwardToHost;
        return CombatRoute.ResolveHere;
    }

    /// <summary>
    /// 동작 연출(모션·먼지)을 이 자리에서 바로 재생할지.
    /// 호스트가 게스트 선수의 요청을 대신 실행할 때는 방송이 호스트에도 재생되므로 여기서 재생하지 않는다.
    /// </summary>
    public static bool PlaysActionPresentationLocally(in CombatRouteInputs s) => !s.Networked || s.IsOwner;

    /// <summary>온라인에서 이 프로세스가 판정할 때 다른 클라이언트에 동작 연출을 방송한다.</summary>
    public static bool BroadcastsActionPresentation(in CombatRouteInputs s) =>
        s.Networked && Select(s) == CombatRoute.ResolveHere;

    /// <summary>오프라인이면 항상, 온라인이면 서버만 판정한다. 직접 P2P가 준비되면 방어자가 판정한다.</summary>
    public static bool CanResolveHits(in CombatRouteInputs s) =>
        (!s.Networked || s.IsServer) && !s.DirectPeerReady;
}
