using UnityEngine;

/// <summary>피격자가 이 공격을 어떤 방어로 막을 수 있는지.</summary>
public enum CombatDefenseKind
{
    Unblockable,
    Attack,
    Tackle,
}

public enum CombatHitOutcome
{
    Hit,
    Blocked,
    Evaded,
}

/// <summary>동작 하나가 적중했을 때의 결과 값. 오프라인과 직접 P2P가 같은 값을 쓴다.</summary>
public readonly struct CombatHitProfile
{
    public CombatActionKind Kind { get; }
    public float KnockbackForce { get; }
    public float StunDuration { get; }
    public bool ReleasesBall { get; }
    public float BallKnockbackForce { get; }
    public CombatDefenseKind Defense { get; }
    public bool AwardsPower { get; }
    public PowerGaugeGainSource GainSource { get; }
    /// <summary>피격 이펙트·소리·카메라 흔들림을 재생하는지.</summary>
    public bool HasHitPresentation { get; }

    public CombatHitProfile(
        CombatActionKind kind,
        float knockbackForce,
        float stunDuration,
        bool releasesBall,
        float ballKnockbackForce,
        CombatDefenseKind defense,
        bool awardsPower,
        PowerGaugeGainSource gainSource,
        bool hasHitPresentation)
    {
        Kind = kind;
        KnockbackForce = knockbackForce;
        StunDuration = stunDuration;
        ReleasesBall = releasesBall;
        BallKnockbackForce = ballKnockbackForce;
        Defense = defense;
        AwardsPower = awardsPower;
        GainSource = gainSource;
        HasHitPresentation = hasHitPresentation;
    }
}

/// <summary>
/// 피격 규칙의 단일 출처: 동작별 수치·보상, 막기 → 회피 판정 순서, 피격 방향 계산.
/// 실제 적용(넉백·스턴 적용, 연출, 보상 지급 경로)은 호출하는 쪽이 경로에 맞게 처리한다.
/// </summary>
public static class CombatHitRules
{
    public const float PowerStunDuration = 0.7f;
    private const float HitEffectBackOffset = 0.3f;

    /// <summary>동작의 피격 프로필을 얻는다. 잡기처럼 피격이 아닌 동작은 false.</summary>
    public static bool TryGetProfile(CombatConfig config, CombatActionKind kind, out CombatHitProfile profile)
    {
        switch (kind)
        {
            case CombatActionKind.Punch:
                profile = FromDefinition(config, kind, CombatActionId.BasicPunch, PowerGaugeGainSource.BasicPunchHit);
                return true;

            case CombatActionKind.CrossPunch:
                profile = FromDefinition(config, kind, CombatActionId.CrossPunch, PowerGaugeGainSource.CrossPunchHit);
                return true;

            case CombatActionKind.SlideTackle:
                CombatConfig.TackleSettings tackle = config.Tackle;
                profile = new CombatHitProfile(
                    kind, tackle.knockbackForce, tackle.hitStunTime, true, tackle.ballKnockForce,
                    CombatDefenseKind.Tackle, true, PowerGaugeGainSource.SlideTackleHit, true);
                return true;

            case CombatActionKind.PowerStun:
                profile = new CombatHitProfile(
                    kind, 0f, PowerStunDuration, false, 0f,
                    CombatDefenseKind.Unblockable, false, default, false);
                return true;

            default:
                profile = default;
                return false;
        }
    }

    /// <summary>
    /// 막기 → 무적 회피 순서로 판정한다. 막으면 피격자의 방어 창이 소비되고,
    /// 회피하면 피격자에게 회피를 알린다. 둘 다 아니면 Hit.
    /// </summary>
    public static CombatHitOutcome CheckDefense(
        in CombatHitProfile profile,
        CharacterState victim,
        DefenseController defense,
        Vector3 attackerPosition)
    {
        if (defense != null && profile.Defense != CombatDefenseKind.Unblockable)
        {
            bool blocked = profile.Defense == CombatDefenseKind.Tackle
                ? defense.TryBlockTackle(attackerPosition)
                : defense.TryBlockAttack(attackerPosition);
            if (blocked)
                return CombatHitOutcome.Blocked;
        }

        if (victim == null || victim.IsInvulnerable)
        {
            victim?.NotifyEvaded();
            return CombatHitOutcome.Evaded;
        }

        return CombatHitOutcome.Hit;
    }

    /// <summary>공격자 → 피격자 수평 방향과 피격 이펙트 위치. 같은 위치면 fallback 방향을 쓴다.</summary>
    public static void GetHitGeometry(
        Vector3 victimPosition,
        Vector3 attackerPosition,
        Vector3 fallbackDirection,
        out Vector3 direction,
        out Vector3 hitPosition)
    {
        direction = CharacterMovementUtility.FlattenOrFallback(victimPosition - attackerPosition, fallbackDirection);
        hitPosition = victimPosition + Vector3.up - direction * HitEffectBackOffset;
    }

    /// <summary>피격으로 놓친 공에 줄 충격: 피격 방향으로 force, 위로 force의 30%.</summary>
    public static Vector3 GetBallReleaseImpulse(Vector3 direction, float force) =>
        direction * force + Vector3.up * (force * 0.3f);

    private static CombatHitProfile FromDefinition(
        CombatConfig config,
        CombatActionKind kind,
        CombatActionId id,
        PowerGaugeGainSource gainSource)
    {
        // 정의가 없으면 예전 P2P 경로처럼 0 값으로 둔다.
        config.TryGetAction(id, out CombatActionDefinition action);
        return new CombatHitProfile(
            kind, action.knockbackForce, action.hitStunTime, action.releaseBallOnHit, action.ballKnockbackForce,
            CombatDefenseKind.Attack, true, gainSource, true);
    }
}
