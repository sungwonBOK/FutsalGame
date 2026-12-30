using UnityEngine;

/// <summary>오프라인 경기: 모든 판정과 연출을 이 프로세스에서 바로 처리한다.</summary>
public sealed class OfflineCombatAuthority : ICombatAuthority
{
    private readonly ICombatLocalEffects effects;

    public OfflineCombatAuthority(ICombatLocalEffects effects)
    {
        this.effects = effects;
    }

    public bool CanResolveHits => true;

    public CombatSubmitResult Submit(CombatActionKind kind, Vector3 lockedDirection, Vector3 requestedDirection)
    {
        if (HasActionPresentation(kind))
            effects.PlayActionPresentationLocal(kind);
        return CombatSubmitResult.ResolveHere;
    }

    public void PublishHit(CharacterState victim, Vector3 hitPosition, Vector3 hitDirection) =>
        effects.PlayHitPresentationLocal(hitPosition, hitDirection, involvesLocalPlayer: true);

    public void PublishBlock(CharacterState victim, Vector3 attackerPosition)
    {
        // 막기 모션과 보상은 판정하면서 DefenseController가 이미 처리했다.
    }

    public void AwardPower(PowerGaugeGainSource source) => effects.AddPowerLocal(source);

    public bool AllowsLocalGrabEscape => true;

    public void NotifyGrabCancelled()
    {
    }

    /// <summary>
    /// 파워스턴은 별도 동작 모션 없이 대상의 스턴만 보여준다.
    /// 잡기 모션은 <see cref="GrabController"/>가 잡기에 성공했을 때 재생한다.
    /// </summary>
    public static bool HasActionPresentation(CombatActionKind kind) =>
        kind != CombatActionKind.PowerStun && kind != CombatActionKind.Grab;
}
