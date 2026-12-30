using UnityEngine;

/// <summary>
/// 다른 플레이어에게서 온 전투 메시지를 이 선수에게 적용하는 네트워크 쪽 경계.
/// 직접 P2P 피격 판정(방어자 쪽), 결과 연출, 잡기 세션, 호스트가 확인하는 피격 보고와 AI 접촉을 맡는다.
/// 피격 규칙은 <see cref="CombatHitRules"/>, 실제 적용은 <see cref="CombatController"/>의
/// 네트워크를 모르는 공개 메서드를 쓴다. <see cref="NetworkPlayerAgent"/>가 소유한다.
/// </summary>
public sealed class NetworkCombatReceiver
{
    private static readonly Collider[] OverlapBuffer = new Collider[16];

    private readonly NetworkPlayerAgent agent;
    private readonly CombatController combat;
    private readonly Transform transform;
    private readonly CharacterState state;
    private readonly DefenseController defense;
    private readonly GrabController grab;
    private readonly CharacterAnimator anim;

    /// <param name="agent">null이면 네트워크에 스폰되지 않은 선수로 다룬다(테스트용).</param>
    public NetworkCombatReceiver(NetworkPlayerAgent agent, CombatController combat)
    {
        this.agent = agent;
        this.combat = combat;
        transform = combat.transform;
        state = combat.GetComponent<CharacterState>();
        defense = combat.GetComponent<DefenseController>();
        grab = combat.GetComponent<GrabController>();
        anim = combat.GetComponent<CharacterAnimator>();
    }

    private CombatConfig Config => combat.Config;

    /// <summary>받는 쪽 판정 권한. 오프라인이면 항상, 온라인이면 서버만.</summary>
    private bool HasHitAuthority => agent == null || !agent.IsSpawned || agent.IsServer;

    // ---------------- 직접 P2P: 대상 찾기 ----------------

    /// <summary>
    /// 직접 P2P 동작이 닿을 상대를 찾는다. 지연을 감안해 오프라인보다 사거리를 조금 넓힌다.
    /// 같은 소유자의 선수는 제외하고, AI에게는 잡기와 파워스턴을 걸지 않는다.
    /// </summary>
    public bool TryFindInteractionTarget(CombatActionKind actionKind, Vector3 direction, out CharacterState target)
    {
        target = null;
        if (!TryGetInteractionReach(actionKind, out float range, out float radius))
            return false;

        Vector3 center = transform.position + CharacterMovementUtility.FlattenOrFallback(direction, transform.forward) * range;
        int count = Physics.OverlapSphereNonAlloc(center, radius, OverlapBuffer);
        float nearestDistanceSq = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            CharacterState candidate = OverlapBuffer[i].GetComponentInParent<CharacterState>();
            NetworkPlayerAgent candidateAgent = candidate != null ? candidate.GetComponent<NetworkPlayerAgent>() : null;
            if (candidate == null || candidate == state || candidateAgent == null || !candidateAgent.IsSpawned
                || (candidateAgent.IsAIControlled
                    ? actionKind == CombatActionKind.Grab || actionKind == CombatActionKind.PowerStun
                    : agent != null && candidateAgent.OwnerClientId == agent.OwnerClientId))
                continue;

            float distanceSq = (candidate.transform.position - center).sqrMagnitude;
            if (distanceSq < nearestDistanceSq)
            {
                target = candidate;
                nearestDistanceSq = distanceSq;
            }
        }

        return target != null;
    }

    private bool TryGetInteractionReach(CombatActionKind actionKind, out float range, out float radius)
    {
        CombatActionDefinition action;
        switch (actionKind)
        {
            case CombatActionKind.PowerStun:
                range = Config.PowerStunRange + 0.08f;
                radius = Config.PowerStunRadius;
                return true;

            case CombatActionKind.Punch:
                if (!Config.TryGetAction(CombatActionId.BasicPunch, out action))
                    break;
                range = action.range + 0.08f;
                radius = action.radius;
                return true;

            case CombatActionKind.CrossPunch:
                if (!Config.TryGetAction(CombatActionId.CrossPunch, out action))
                    break;
                range = action.range + 0.10f;
                radius = action.radius;
                return true;

            case CombatActionKind.SlideTackle:
                range = 0f;
                radius = Config.Tackle.hitRadius + 0.12f;
                return true;

            default:
                range = Config.Grab.range + 0.05f;
                radius = Config.Grab.radius;
                return true;
        }

        range = 0f;
        radius = 0f;
        return false;
    }

    /// <summary>펀치가 닿는 순간의 방향. 규칙은 오프라인과 같다.</summary>
    public Vector3 ResolveContactDirection() => combat.ResolveContactDirection();

    // ---------------- 직접 P2P: 방어자 쪽 판정 ----------------

    /// <summary>상대의 동작이 이 선수(방어자)에게 닿았다. 막기 → 회피 → 적중을 판정하고 적용한다.</summary>
    public P2pCombatResolution ResolveInteraction(CombatActionKind actionKind, Vector3 attackerOrigin, ulong attackerClientId)
    {
        if (actionKind == CombatActionKind.Grab)
            return ResolveGrab(attackerOrigin, attackerClientId);

        if (!CombatHitRules.TryGetProfile(Config, actionKind, out CombatHitProfile profile))
            return P2pCombatResolution.Evade;

        switch (CombatHitRules.CheckDefense(profile, state, defense, attackerOrigin))
        {
            case CombatHitOutcome.Blocked: return P2pCombatResolution.Block;
            case CombatHitOutcome.Evaded: return P2pCombatResolution.Evade;
        }

        uint possessionRevision = profile.ReleasesBall && combat.TryGetComponent(out PlayerBallHandler handler) && handler.HasBall
            ? handler.PossessionRevision : 0;
        bool stuns = state != null && !state.IsStunProtected;
        agent?.ReportConfirmedHit(attackerClientId, actionKind, attackerOrigin, possessionRevision, stuns);
        combat.ApplyHitToSelf(attackerOrigin, profile);
        return P2pCombatResolution.Hit;
    }

    // 잡기는 피격 규칙 밖이다. 막기 → 회피 → 잡기 세션 순서만 유지한다.
    private P2pCombatResolution ResolveGrab(Vector3 attackerOrigin, ulong attackerClientId)
    {
        if (defense != null && defense.TryBlockAttack(attackerOrigin))
            return P2pCombatResolution.Block;

        if (state == null || state.IsInvulnerable)
        {
            state?.NotifyEvaded();
            return P2pCombatResolution.Evade;
        }

        return TryFindHuman(attackerClientId, out NetworkPlayerAgent attacker)
            && attacker.TryGetComponent(out GrabController attackerGrab)
            && attackerGrab.BeginResolvedGrab(state, Config.Grab)
            ? P2pCombatResolution.Hit
            : P2pCombatResolution.Evade;
    }

    // ---------------- 직접 P2P: 연출과 잡기 세션 ----------------

    /// <summary>방어자가 보낸 판정 결과를 공격자(이 선수) 화면에 연출하고 게이지를 올린다.</summary>
    public void PlayResultPresentation(ulong defenderClientId, CombatActionKind actionKind, P2pCombatResolution resolution, Vector3 attackerOrigin, Vector3 actionDirection)
    {
        if (resolution != P2pCombatResolution.Hit
            || !CombatHitRules.TryGetProfile(Config, actionKind, out CombatHitProfile profile)
            || !profile.HasHitPresentation)
        {
            return;
        }

        if (!TryFindHuman(defenderClientId, out NetworkPlayerAgent defender))
            return;

        if (profile.AwardsPower)
            combat.AddPowerLocal(profile.GainSource);

        CombatHitRules.GetHitGeometry(
            defender.transform.position, attackerOrigin, actionDirection,
            out Vector3 hitDirection, out Vector3 hitPosition);
        combat.PlayHitPresentationLocal(hitPosition, hitDirection, involvesLocalPlayer: true);
    }

    public void PlayPresentation(P2pPresentationAction action, P2pPresentationProfile profile, Vector3 attackerOrigin)
    {
        // 손상되거나 새 버전 패킷의 알 수 없는 동작은 재생하지 않는다.
        if (!P2pPresentationRouting.TryGetPose(action, out CharacterActionPose pose))
            return;

        if (pose == CharacterActionPose.Block)
        {
            DefenseBlockDirection blockDirection = DefenseWindow.ResolveDirection(
                transform.position,
                transform.forward,
                attackerOrigin);
            anim?.PlayActionPose(pose, profile.ClipStartOffset, blockDirection);
            return;
        }

        if (pose == CharacterActionPose.Tackle)
            combat.PlaySlideDustLocal();

        anim?.PlayActionPose(pose, profile.ClipStartOffset, DefenseBlockDirection.Right, GetMotionSpeed(action));
    }

    private float GetMotionSpeed(P2pPresentationAction action)
    {
        switch (action)
        {
            case P2pPresentationAction.Punch: return Config.GetMotionSpeed(CombatActionKind.Punch);
            case P2pPresentationAction.CrossPunch: return Config.GetMotionSpeed(CombatActionKind.CrossPunch);
            default: return 1f;
        }
    }

    public void CancelPresentation(P2pPresentationCancelStyle cancelStyle)
    {
        anim?.CancelActionPose(immediate: cancelStyle == P2pPresentationCancelStyle.Immediate);
    }

    /// <summary>이 선수가 해당 플레이어를 잡은 상태로 만든다. 구경하는 화면에서도 같은 두 사람에게 적용한다.</summary>
    public void BeginGrabOn(ulong heldClientId)
    {
        if (TryFindHuman(heldClientId, out NetworkPlayerAgent held) && held.TryGetComponent(out CharacterState heldState))
            grab?.BeginResolvedGrab(heldState, Config.Grab);
    }

    /// <summary>이 선수가 하고 있던 잡기를 푼다.</summary>
    public void ReleaseGrab() => grab?.Release();

    // ---------------- 호스트 확인: 피격 보고와 AI 접촉 ----------------

    /// <summary>방어자가 보고한 확정 피격의 스턴을 호스트 쪽 복제본에 반영한다.</summary>
    public void MirrorConfirmedHitStun(CombatActionKind kind)
    {
        if (CombatHitRules.TryGetProfile(Config, kind, out CombatHitProfile profile) && profile.StunDuration > 0f)
            state?.ApplyConfirmedStun(profile.StunDuration);
    }

    /// <summary>확정 피격으로 공을 놓쳐야 하면, 보고 당시의 소유가 아직 유효할 때만 공을 떨어뜨린다.</summary>
    public void ApplyConfirmedBallHit(CombatActionKind kind, Vector3 attackerOrigin, uint possessionRevision)
    {
        if (!GameManager.PlayActive || !NetworkBall.LocalHasAuthority
            || kind != CombatActionKind.Punch && kind != CombatActionKind.CrossPunch && kind != CombatActionKind.SlideTackle
            || !combat.TryGetComponent(out PlayerBallHandler handler) || !handler.OwnsPossession(possessionRevision))
        {
            return;
        }

        if (CombatHitRules.TryGetProfile(Config, kind, out CombatHitProfile profile) && profile.ReleasesBall)
        {
            CombatHitRules.GetHitGeometry(transform.position, attackerOrigin, transform.forward, out Vector3 direction, out _);
            handler.ForceRelease(CombatHitRules.GetBallReleaseImpulse(direction, profile.BallKnockbackForce));
        }
    }

    /// <summary>보고된 공격 위치에서 이 선수(공격자)의 동작이 대상에게 닿을 수 있었는지.</summary>
    public bool IsPlausibleContact(CombatActionKind kind, Vector3 attackerOrigin, Vector3 targetPosition)
    {
        float reach;
        if (kind == CombatActionKind.SlideTackle)
            reach = Config.Tackle.distance + Config.Tackle.hitRadius;
        else if (kind == CombatActionKind.PowerStun)
            reach = Config.PowerStunRange + Config.PowerStunRadius;
        else if ((kind == CombatActionKind.Punch || kind == CombatActionKind.CrossPunch)
            && Config.TryGetAction(kind == CombatActionKind.CrossPunch ? CombatActionId.CrossPunch : CombatActionId.BasicPunch, out CombatActionDefinition action))
            reach = action.range + action.radius;
        else
            return false;

        // 직접 P2P는 펀치면 주먹이 닿은 위치를, 그 밖에는 시작 위치를 보고한다. 보고가 도착하기 전에 복제된 선수들이 움직였을 수 있다.
        float maxDistance = reach + 2f;
        Vector3 fromObservedAttacker = transform.position - attackerOrigin;
        Vector3 toTarget = targetPosition - attackerOrigin;
        fromObservedAttacker.y = toTarget.y = 0f;
        return fromObservedAttacker.sqrMagnitude <= maxDistance * maxDistance
            && toTarget.sqrMagnitude <= maxDistance * maxDistance;
    }

    /// <summary>
    /// 호스트가 사람 → AI 접촉 요청을 확인한다. 경기 중이고 판정 권한이 있으며,
    /// 호스트 쪽에서 봐도 같은 대상이 닿을 때만 피격을 적용한다.
    /// </summary>
    public void ResolveAiContact(CharacterState target, CombatActionKind kind, Vector3 direction)
    {
        if (!GameManager.PlayActive || !HasHitAuthority || target == null
            || !TryFindInteractionTarget(kind, direction, out CharacterState observed) || observed != target)
        {
            return;
        }

        combat.TryResolveConfirmedContact(target, kind);
    }

    /// <summary>해당 클라이언트가 조종하는 사람 선수를 찾는다. AI는 호스트 소유라 제외한다.</summary>
    public static bool TryFindHuman(ulong clientId, out NetworkPlayerAgent human)
    {
        foreach (NetworkPlayerAgent candidate in Object.FindObjectsOfType<NetworkPlayerAgent>())
        {
            if (candidate.IsSpawned && !candidate.IsAIControlled && candidate.OwnerClientId == clientId)
            {
                human = candidate;
                return true;
            }
        }

        human = null;
        return false;
    }
}
