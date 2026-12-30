using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class DefenseController : MonoBehaviour
{
    private CharacterLocomotion locomotion;
    private CharacterAnimator characterAnimator;
    private readonly DefenseWindow defenseWindow = new DefenseWindow();

    /// <summary>방어가 시작되면 true, 공격을 막아 방어를 써 버리면 false로 알린다.</summary>
    public event Action<bool> DefenseChanged;

    public bool IsDefending => defenseWindow.IsActive(Time.time);

    private void Awake()
    {
        locomotion = GetComponent<CharacterLocomotion>();
        characterAnimator = GetComponent<CharacterAnimator>();
    }

    public bool TryStartDefense()
    {
        if (locomotion == null || !locomotion.TrySpendStamina(locomotion.DodgeCost))
            return false;

        defenseWindow.Begin(Time.time);
        DefenseChanged?.Invoke(true);
        return true;
    }

    /// <summary>다른 프로세스에서 시작하거나 끝난 방어를 이 복제본에 반영한다(스태미나·알림 없음).</summary>
    public void MirrorDefense(bool active)
    {
        if (active)
            defenseWindow.Begin(Time.time);
        else
            defenseWindow.End();
    }

    /// <summary>다른 프로세스가 판정한 막기를 이 선수에게 적용한다: 방어를 써 버리고 모션과 보상을 준다.</summary>
    public void ApplyConfirmedBlock(Vector3 attackerPosition)
    {
        defenseWindow.End();
        PlayBlockPresentation(attackerPosition);
        GetComponent<PowerGauge>()?.TryAdd(PowerGaugeGainSource.DefenseSuccess);
    }

    /// <summary>막기 모션만 재생한다(판정·보상 없음).</summary>
    public void PlayBlockPresentation(Vector3 attackerPosition) =>
        characterAnimator?.PlayBlock(DefenseWindow.ResolveDirection(transform.position, transform.forward, attackerPosition));

    public bool TryBlockAttack(Vector3 attackerPosition)
    {
        return TryBlock(attackerPosition, false);
    }

    public bool TryBlockTackle(Vector3 attackerPosition)
    {
        return TryBlock(attackerPosition, true);
    }

    private bool TryBlock(Vector3 attackerPosition, bool isTackle)
    {
        if (!defenseWindow.TryBlock(
                Time.time,
                transform.position,
                transform.forward,
                attackerPosition,
                out DefenseBlockDirection direction))
        {
            return false;
        }

        DefenseChanged?.Invoke(false);
        if (isTackle)
            PlayTackleBlock(direction);
        else
            characterAnimator?.PlayBlock(direction);
        GetComponent<PowerGauge>()?.TryAdd(PowerGaugeGainSource.DefenseSuccess);
        return true;
    }

    private void PlayTackleBlock(DefenseBlockDirection direction)
    {
        // Dedicated tackle-block animation and response behavior will replace this fallback.
        characterAnimator?.PlayBlock(direction);
    }
}
