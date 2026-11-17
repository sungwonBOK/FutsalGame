using System;
using UnityEngine;

/// <summary>
/// 전투 동작의 대상 찾기와 조준 보정. 한 선수 기준으로 동작하며 상태를 갖지 않는다.
/// 물리 조회는 공용 버퍼를 써서 동작마다 배열을 새로 만들지 않는다.
/// </summary>
public sealed class CombatTargeting
{
    /// <summary>
    /// 한 번의 조회에서 받을 최대 콜라이더 수. 선수 몇 명과 벽·공·골대 정도라 충분하다.
    /// 넘치면 일부 후보를 못 볼 수 있으므로 넉넉히 잡는다.
    /// </summary>
    private const int MaxOverlaps = 32;

    // 메인 스레드에서만 쓰고 조회 안에서 다시 조회하지 않으므로 모든 선수가 같이 써도 안전하다.
    private static readonly Collider[] OverlapBuffer = new Collider[MaxOverlaps];

    private readonly Transform owner;
    private readonly CharacterState self;

    public CombatTargeting(Transform owner, CharacterState self)
    {
        this.owner = owner ? owner : throw new ArgumentNullException(nameof(owner));
        this.self = self;
    }

    /// <summary>구 안에서 중심에 가장 가까운 다른 선수. 없으면 null.</summary>
    public CharacterState FindNearest(Vector3 center, float radius)
    {
        int count = Physics.OverlapSphereNonAlloc(center, radius, OverlapBuffer);
        CharacterState nearest = null;
        float nearestDistanceSq = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            CharacterState candidate = OverlapBuffer[i].GetComponentInParent<CharacterState>();
            if (candidate == null || candidate == self)
                continue;

            float distanceSq = (candidate.transform.position - center).sqrMagnitude;
            if (distanceSq < nearestDistanceSq)
            {
                nearest = candidate;
                nearestDistanceSq = distanceSq;
            }
        }

        return nearest;
    }

    /// <summary>조준 방향에서 maxAngle 안에 있고, 그중 각도가 가장 작은 다른 선수. 없으면 null.</summary>
    public CharacterState FindForwardAssistTarget(Vector3 direction, float range, float maxAngle)
    {
        Vector3 origin = owner.position;
        int count = Physics.OverlapSphereNonAlloc(origin, Mathf.Max(0.01f, range), OverlapBuffer);
        CharacterState best = null;
        float bestAngle = float.PositiveInfinity;

        for (int i = 0; i < count; i++)
        {
            CharacterState candidate = OverlapBuffer[i].GetComponentInParent<CharacterState>();
            if (candidate == null || candidate == self)
                continue;

            Vector3 toCandidate = candidate.transform.position - origin;
            toCandidate.y = 0f;
            if (toCandidate.sqrMagnitude < 0.0001f)
                continue;

            float angle = Vector3.Angle(direction, toCandidate.normalized);
            if (angle <= maxAngle && angle < bestAngle)
            {
                best = candidate;
                bestAngle = angle;
            }
        }

        return best;
    }

    /// <summary>
    /// 입력 방향을 평면 단위 벡터로 정리하고(없으면 바라보는 방향), 앞쪽 상대가 있으면 그쪽으로 살짝 보정한다.
    /// </summary>
    public Vector3 ResolveDirection(Vector3 requestedDirection, CombatConfig.AssistSettings assist)
    {
        Vector3 direction = CharacterMovementUtility.NormalizePlanar(requestedDirection);
        if (direction.sqrMagnitude < 0.0001f)
            direction = CharacterMovementUtility.ResolveActionDirection(false, Vector3.zero, owner.forward);

        CharacterState target = FindForwardAssistTarget(direction, assist.forwardAutoAimRange, assist.forwardAutoAimAngle);
        if (target == null)
            return direction;

        return CorrectTowardTarget(
            owner.position,
            direction,
            target.transform.position,
            assist.forwardAutoAimAngle,
            assist.forwardAutoAimStrength);
    }

    /// <summary>의도한 방향이 대상과 maxAngle 안이면 strength만큼 대상 쪽으로 돌린다.</summary>
    public static Vector3 CorrectTowardTarget(
        Vector3 origin,
        Vector3 intendedDirection,
        Vector3 targetPosition,
        float maxAngle,
        float strength)
    {
        Vector3 intended = CharacterMovementUtility.NormalizePlanar(intendedDirection);
        if (intended.sqrMagnitude < 0.0001f)
            intended = Vector3.forward;

        Vector3 toTarget = targetPosition - origin;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < 0.0001f)
            return intended;

        Vector3 targetDirection = toTarget.normalized;
        float angle = Vector3.Angle(intended, targetDirection);
        if (angle > maxAngle)
            return intended;

        return Vector3.Slerp(intended, targetDirection, Mathf.Clamp01(strength)).normalized;
    }
}
