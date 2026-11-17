using UnityEngine;

/// <summary>
/// 온라인 경기의 전투 권한. 매 동작마다 <see cref="CombatRoutePolicy"/>로 경로를 다시 골라
/// 직접 P2P(방어자 판정), 게스트→호스트 RPC, 호스트 판정+방송 중 하나를 실행한다.
/// <see cref="NetworkPlayerAgent"/>가 스폰 시 주입하고 디스폰 시 해제한다.
/// </summary>
public sealed class NetworkCombatAuthority : ICombatAuthority
{
    private readonly NetworkPlayerAgent agent;
    private readonly CombatController combat;

    public NetworkCombatAuthority(NetworkPlayerAgent agent, CombatController combat)
    {
        this.agent = agent;
        this.combat = combat;
    }

    public bool CanResolveHits => CombatRoutePolicy.CanResolveHits(CurrentInputs(out _));

    public CombatSubmitResult Submit(CombatActionKind kind, Vector3 lockedDirection, Vector3 requestedDirection)
    {
        CombatRouteInputs inputs = CurrentInputs(out DirectP2pCombatSync directP2p);

        if (kind == CombatActionKind.Grab)
        {
            // 잡기는 직접 P2P로만 전송한다. 그 밖에는 기존처럼 이 프로세스에서 잡고, NGO 요청·방송은 없다.
            return CombatRoutePolicy.Select(inputs) == CombatRoute.DirectPeer
                && TryBeginDirectPeerAction(directP2p, kind, lockedDirection, combat.TackleActiveTime)
                    ? CombatSubmitResult.HandledElsewhere
                    : CombatSubmitResult.ResolveHere;
        }

        if (CombatRoutePolicy.Select(inputs) == CombatRoute.DirectPeer)
        {
            if (kind == CombatActionKind.PowerStun)
            {
                // 파워스턴은 대상이 있을 때만 시작하고, 실패해도 다른 경로로 넘기지 않는다.
                if (agent.CombatReceiver == null || !agent.CombatReceiver.TryFindInteractionTarget(kind, lockedDirection, out _))
                    return CombatSubmitResult.Rejected;
                return TryBeginDirectPeerAction(directP2p, kind, lockedDirection, combat.TackleActiveTime)
                    ? CombatSubmitResult.HandledElsewhere
                    : CombatSubmitResult.Rejected;
            }

            if (TryBeginDirectPeerAction(directP2p, kind, lockedDirection, combat.TackleActiveTime))
                return CombatSubmitResult.HandledElsewhere;

            // 직접 P2P를 시작하지 못하면 기존처럼 NGO 경로로 이어서 처리한다.
            inputs = new CombatRouteInputs(inputs.Networked, inputs.IsOwner, inputs.IsServer, directPeerReady: false);
        }

        bool presents = OfflineCombatAuthority.HasActionPresentation(kind);

        // 동작한 본인은 곧바로, 나머지는 방송으로 한 번씩만 재생한다.
        if (presents && CombatRoutePolicy.PlaysActionPresentationLocally(inputs))
            combat.PlayActionPresentationLocal(kind);

        if (CombatRoutePolicy.Select(inputs) == CombatRoute.ForwardToHost)
        {
            agent.RequestCombatActionRpc(kind, requestedDirection);
            return CombatSubmitResult.HandledElsewhere;
        }

        if (presents && CombatRoutePolicy.BroadcastsActionPresentation(inputs))
            agent.BroadcastCombatAnimation(kind);

        return CombatRoutePolicy.CanResolveHits(inputs)
            ? CombatSubmitResult.ResolveHere
            : CombatSubmitResult.Rejected;
    }

    public void PublishHit(CharacterState victim, Vector3 hitPosition, Vector3 hitDirection)
    {
        if (!agent.IsSpawned)
        {
            combat.PlayHitPresentationLocal(hitPosition, hitDirection, involvesLocalPlayer: true);
            return;
        }

        NetworkPlayerAgent victimAgent = victim != null ? victim.GetComponent<NetworkPlayerAgent>() : null;
        ulong victimObjectId = victimAgent != null && victimAgent.IsSpawned ? victimAgent.NetworkObjectId : 0;
        agent.BroadcastHitPresentation(hitPosition, hitDirection, victimObjectId); // 호스트 자신도 포함해 재생된다
    }

    public void AwardPower(PowerGaugeGainSource source)
    {
        // 호스트가 원격 소유자의 선수를 대신 판정했다면 게이지는 소유자 쪽에서 올린다.
        if (agent.IsSpawned && !agent.IsOwner)
            agent.ServerAwardHitPower(source);
        else
            combat.AddPowerLocal(source);
    }

    public bool AllowsLocalGrabEscape => !CurrentInputs(out _).DirectPeerReady;

    public void NotifyGrabCancelled()
    {
        DirectP2pCombatSync directP2p = combat.GetComponent<DirectP2pCombatSync>();
        if (directP2p != null && directP2p.HasActiveLocalGrab)
            directP2p.SendGrabReleased();
    }

    private CombatRouteInputs CurrentInputs(out DirectP2pCombatSync directP2p)
    {
        directP2p = combat.GetComponent<DirectP2pCombatSync>();
        return new CombatRouteInputs(
            networked: agent.IsSpawned,
            isOwner: agent.IsOwner,
            isServer: agent.IsServer,
            directPeerReady: directP2p != null && directP2p.IsReady);
    }

    /// <summary>
    /// 직접 P2P 동작을 시작한다. 방어자가 판정할 접촉 지연과 동작 수명을 함께 보낸다.
    /// </summary>
    private static bool TryBeginDirectPeerAction(
        DirectP2pCombatSync directP2p, CombatActionKind kind, Vector3 direction, float tackleActiveTime)
    {
        if (directP2p == null || !directP2p.IsReady)
            return false;

        float contactDelay = GetContactDelay(kind);
        float lifetime = kind == CombatActionKind.SlideTackle
            ? Mathf.Max(0.5f, tackleActiveTime + 0.25f)
            : Mathf.Max(0.8f, contactDelay + 0.25f);
        return directP2p.TryBeginLocalAction(kind, direction, contactDelay, lifetime);
    }

    private static float GetContactDelay(CombatActionKind kind)
    {
        switch (kind)
        {
            case CombatActionKind.Punch: return 0.30f;
            case CombatActionKind.CrossPunch: return 0.60f;
            case CombatActionKind.SlideTackle:
            case CombatActionKind.Grab: return 0.10f;
            default: return 0f;
        }
    }
}
