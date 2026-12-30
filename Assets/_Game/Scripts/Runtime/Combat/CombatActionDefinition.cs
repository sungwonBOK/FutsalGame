using System;
using UnityEngine;

[Serializable]
public struct CombatActionDefinition
{
    public CombatActionId id;
    [Min(0f)] public float cooldown;
    [Min(0f)] public float range;
    [Min(0f)] public float radius;
    [Min(0f)] public float knockbackForce;
    [Min(0f)] public float hitStunTime;
    public bool releaseBallOnHit;
    [Min(0f)] public float ballKnockbackForce;
    public string animationTrigger;
    [Min(0.01f)] public float animationSpeed;
    [Tooltip("모션이 시작되고 주먹이 상대에게 닿기까지의 시간(초). 이때 판정과 피격 효과가 나오고, 모션 빠르기도 이 시각에 맞춰진다.")]
    [Min(0f)] public float contactTime;

    public CombatActionDefinition(CombatActionId id, float cooldown, float range, float radius, float knockbackForce, float hitStunTime, bool releaseBallOnHit, float ballKnockbackForce, string animationTrigger, float animationSpeed, float contactTime)
    {
        this.id = id;
        this.cooldown = cooldown;
        this.range = range;
        this.radius = radius;
        this.knockbackForce = knockbackForce;
        this.hitStunTime = hitStunTime;
        this.releaseBallOnHit = releaseBallOnHit;
        this.ballKnockbackForce = ballKnockbackForce;
        this.animationTrigger = animationTrigger;
        this.animationSpeed = animationSpeed;
        this.contactTime = contactTime;
    }
}
