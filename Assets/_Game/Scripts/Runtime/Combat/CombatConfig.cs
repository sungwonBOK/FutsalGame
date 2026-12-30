using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Futsal Brawl/Combat/Combat Config")]
public class CombatConfig : ScriptableObject
{
    [Serializable]
    public struct PunchSettings
    {
        [Min(0f)] public float prepareTime;
        [Min(0f)] public float activeTime;
        [Min(0f)] public float recoveryTime;
        [Min(0f)] public float range;
        [Min(0f)] public float radius;
        [Min(0f)] public float cooldown;
        [Min(0f)] public float knockbackForce;
        [Min(0f)] public float hitStunTime;

        public PunchSettings(float prepareTime, float activeTime, float recoveryTime, float range, float radius, float cooldown, float knockbackForce, float hitStunTime)
        {
            this.prepareTime = prepareTime;
            this.activeTime = activeTime;
            this.recoveryTime = recoveryTime;
            this.range = range;
            this.radius = radius;
            this.cooldown = cooldown;
            this.knockbackForce = knockbackForce;
            this.hitStunTime = hitStunTime;
        }
    }

    [Serializable]
    public struct TackleSettings
    {
        [Min(0f)] public float prepareTime;
        [Min(0.01f)] public float activeTime;
        [Min(0f)] public float recoveryTime;
        [Min(0f)] public float distance;
        [Min(0f)] public float hitRadius;
        [Min(0f)] public float cooldown;
        [Min(0f)] public float knockbackForce;
        [Min(0f)] public float hitStunTime;
        [Min(0f)] public float ballKnockForce;
        [Tooltip("슬라이딩을 시작하고 발이 뻗어 나가기까지의 시간(초). 그 전에는 맞지 않는다.")]
        [Min(0f)] public float contactTime;

        public TackleSettings(float prepareTime, float activeTime, float recoveryTime, float distance, float hitRadius, float cooldown, float knockbackForce, float hitStunTime, float ballKnockForce, float contactTime)
        {
            this.prepareTime = prepareTime;
            this.activeTime = activeTime;
            this.recoveryTime = recoveryTime;
            this.distance = distance;
            this.hitRadius = hitRadius;
            this.cooldown = cooldown;
            this.knockbackForce = knockbackForce;
            this.hitStunTime = hitStunTime;
            this.ballKnockForce = ballKnockForce;
            this.contactTime = contactTime;
        }
    }

    [Serializable]
    public struct AssistSettings
    {
        [Min(0f)] public float forwardAutoAimRange;
        [Min(0f)] public float forwardAutoAimAngle;
        [Range(0f, 0.35f)] public float forwardAutoAimStrength;

        public AssistSettings(float forwardAutoAimRange, float forwardAutoAimAngle, float forwardAutoAimStrength)
        {
            this.forwardAutoAimRange = forwardAutoAimRange;
            this.forwardAutoAimAngle = forwardAutoAimAngle;
            this.forwardAutoAimStrength = forwardAutoAimStrength;
        }
    }

    [Serializable]
    public struct GrabSettings
    {
        [Min(0f)] public float range;
        [Min(0f)] public float radius;
        [Min(0f)] public float duration;
        [Min(0f)] public float cancelDelay;
        [Range(0f, 1f)] public float holderMovementMultiplier;
        [Min(0f)] public float animationSpeed;

        public GrabSettings(float range, float radius, float duration, float cancelDelay, float holderMovementMultiplier, float animationSpeed)
        {
            this.range = range;
            this.radius = radius;
            this.duration = duration;
            this.cancelDelay = cancelDelay;
            this.holderMovementMultiplier = holderMovementMultiplier;
            this.animationSpeed = animationSpeed;
        }
    }

    [Header("Punch")]
    public PunchSettings Punch = new PunchSettings(0f, 0f, 0f, 1.3f, 0.7f, 1.2f, 8f, 1f);

    [Header("Action Catalog")]
    public CombatActionDefinition[] Actions =
    {
        new CombatActionDefinition(CombatActionId.BasicPunch, 1.2f,
            0.7f, 0.4f,
            4f, 1f, false, 0f,
            "Punch", 1f, 0.52f),
        new CombatActionDefinition(CombatActionId.CrossPunch, 1.2f,
            0.7f, 0.4f,
            8f, 1f, true, 6f,
            "CrossPunch", 2f, 0.52f)
    };

    [Header("Tackle")]
    public TackleSettings Tackle = new TackleSettings(0f, 0.35f, 0f, 4.2f, 0.8f, 3f, 8f, 1f, 6f, 0.1f);

    [Header("Grab")]
    public GrabSettings Grab = new GrabSettings(1.3f, 0.7f, 1.5f, 0.5f, 0.15f, 1.5f);

    [Header("Assist")]
    public AssistSettings Assist = new AssistSettings(2f, 30f, 0.18f);

    [Header("Power Stun")]
    [Tooltip("파워 스턴이 닿는 거리. 모션이 없으므로 펀치 사거리와 따로 정한다.")]
    [Min(0f)] public float PowerStunRange = 1.3f;
    [Min(0f)] public float PowerStunRadius = 0.7f;

    [Header("Stun Protection")]
    [Tooltip("기절이 풀린 뒤 다시 기절하지 않는 시간(초). 0보다 크면 기절 중에 맞아도 기절이 길어지지 않는다. 피격 효과와 넉백은 그대로 나온다.")]
    [Min(0f)] public float StunProtectionTime = 0f;

    /// <summary>펀치 모션을 원래 빠르기로 재생할 때 주먹이 닿는 시각(초). 애니메이션을 바꾸면 다시 잰다.</summary>
    public const float NaturalPunchContactTime = 0.52f;
    /// <summary>주먹이 닿은 뒤 팔을 뻗고 있는 시간(초).</summary>
    public const float MeleeContactDuration = 0.1f;
    private const float GrabContactTime = 0.1f;

    /// <summary>모션 시작부터 상대에게 닿기까지의 시간(초). 오프라인·호스트·직접 P2P가 같은 값을 쓴다.</summary>
    public float GetContactTime(CombatActionKind kind)
    {
        switch (kind)
        {
            case CombatActionKind.Punch:
                return TryGetAction(CombatActionId.BasicPunch, out CombatActionDefinition punch) ? punch.contactTime : 0f;
            case CombatActionKind.CrossPunch:
                return TryGetAction(CombatActionId.CrossPunch, out CombatActionDefinition cross) ? cross.contactTime : 0f;
            case CombatActionKind.SlideTackle: return Tackle.contactTime;
            case CombatActionKind.Grab: return GrabContactTime;
            default: return 0f;
        }
    }

    /// <summary>주먹이 contactTime에 맞춰 닿도록 펀치 모션을 재생할 빠르기.</summary>
    public float GetMotionSpeed(CombatActionKind kind)
    {
        if (kind != CombatActionKind.Punch && kind != CombatActionKind.CrossPunch)
            return 1f;

        float contactTime = GetContactTime(kind);
        return contactTime > 0f ? NaturalPunchContactTime / contactTime : 1f;
    }

    public float TackleVelocity => Tackle.distance / Mathf.Max(0.0001f, Tackle.activeTime);

    public bool TryGetAction(CombatActionId id, out CombatActionDefinition definition)
    {
        if (Actions != null)
        {
            foreach (CombatActionDefinition action in Actions)
            {
                if (action.id == id)
                {
                    definition = action;
                    return true;
                }
            }
        }

        if (id == CombatActionId.CrossPunch)
        {
            definition = new CombatActionDefinition(
                CombatActionId.CrossPunch,
                Punch.cooldown,
                Punch.range,
                Punch.radius,
                Punch.knockbackForce,
                Punch.hitStunTime,
                true,
                Tackle.ballKnockForce,
                "CrossPunch",
                2f,
                0.52f);
            return true;
        }

        definition = default;
        return false;
    }
}
