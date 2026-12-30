using System;
using UnityEngine;

/// <summary>
/// 캐릭터 공용 상태(정상/기절). 플레이어와 상대(더미/AI)가 동일하게 사용한다.
/// 피격 시 넉백 임펄스를 주고 일정 시간 기절시킨다. 기절 중에는 다른 컴포넌트들이
/// 이 상태(IsStunned)를 확인해 이동·전투·공 소유를 모두 막는다.
///
/// 온라인 경기에서 다른 프로세스와 나누는 권한(기절 관리, 넉백 전달, 무적 보고)은
/// 주입된 <see cref="ICharacterStateNetwork"/>가 정한다. 주입이 없으면 오프라인으로 동작한다.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class CharacterState : MonoBehaviour, IMatchResettable
{
    private Rigidbody rb;
    private ICharacterStateNetwork network;
    private float stunUntil = -999f;
    private float invulnerableUntil = -999f;
    private float stunProtectedUntil = -999f;
    private bool managesOwnStun;
    private readonly GrabControlState grabControl = new GrabControlState();
    private GrabController activeGrab;

    /// <summary>현재 기절 중인가.</summary>
    public bool IsStunned { get; private set; }
    public bool IsInvulnerable => Time.time < invulnerableUntil;
    /// <summary>기절이 풀린 뒤 다시 기절하지 않는 시간(초). 0이면 보호하지 않는다.</summary>
    public float StunProtectionTime { get; set; }
    /// <summary>지금 맞아도 새로 기절하거나 기절이 길어지지 않는지.</summary>
    public bool IsStunProtected => StunProtectionTime > 0f && (IsStunned || Time.time < stunProtectedUntil);
    public float LastEvadeTime { get; private set; } = -999f;
    public bool IsHolding => grabControl.IsHolding;
    public bool IsHeld => grabControl.IsHeld;
    public bool IsGrabRestricted => grabControl.RestrictsMovement;
    public float MovementMultiplier => grabControl.MovementMultiplier;

    /// <summary>기절 시간을 직접 관리해도 되는지. 오프라인이면 항상, 온라인이면 권한자만.</summary>
    public bool HasStunAuthority
    {
        get
        {
            if (network == null)
                return true;
            try
            {
                return network.HasStunAuthority;
            }
            catch (Exception error)
            {
                // 판단할 수 없으면 기절을 풀지 않는다(권한자가 복제로 풀어 준다).
                Debug.LogException(error, this);
                return false;
            }
        }
    }

    /// <summary>온라인 권한을 주입한다. null이면 오프라인으로 돌아간다.</summary>
    public void SetNetwork(ICharacterStateNetwork value) => network = value;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    private void Update()
    {
        // 기절이 풀리는 시점도 서버가 정한다. 클라는 복제받은 값을 따른다.
        if (IsStunned && Time.time >= stunUntil && (managesOwnStun || HasStunAuthority))
        {
            managesOwnStun = false;
            EndStun();
        }
    }

    private void EndStun()
    {
        IsStunned = false;
        stunProtectedUntil = Time.time + StunProtectionTime;
    }

    /// <summary>
    /// 피격 처리: 뒤로 밀리는 넉백 임펄스를 주고 stunDuration 동안 기절시킨다.
    /// 이미 기절 중이면 더 긴 쪽으로 연장하고, 기절 보호를 쓰면 넉백만 준다.
    /// </summary>
    public void ApplyHit(Vector3 knockbackImpulse, float stunDuration)
    {
        if (!IsStunProtected)
            ApplyConfirmedStun(stunDuration);

        // 온라인에서는 이동 권한이 소유자에게 있어 여기서 밀어도 곧 덮어써진다.
        if (!TryRouteKnockback(knockbackImpulse))
            ApplyKnockbackImpulse(knockbackImpulse);
    }

    private bool TryRouteKnockback(Vector3 impulse)
    {
        if (network == null)
            return false;
        try
        {
            return network.TryRouteKnockback(impulse);
        }
        catch (Exception error)
        {
            // 기절은 이미 적용됐다. 전달 실패를 로컬로 대신 밀면 온라인 위치가 어긋나므로 기록만 한다.
            Debug.LogException(error, this);
            return true;
        }
    }

    /// <summary>권한자가 이미 정한 기절을 적용한다. 보호 여부는 정한 쪽에서 확인했다.</summary>
    public void ApplyConfirmedStun(float duration)
    {
        IsStunned = true;
        managesOwnStun = false;
        stunUntil = Mathf.Max(stunUntil, Time.time + duration);
    }

    /// <summary>
    /// 이 선수가 직접 판정한 피격을 적용한다. 판정 권한자를 거치지 않으므로
    /// 기절이 풀리는 시점도 이 선수가 스스로 관리한다.
    /// </summary>
    public void ApplySelfResolvedHit(Vector3 knockbackImpulse, float stunDuration)
    {
        if (!IsStunProtected)
        {
            IsStunned = true;
            managesOwnStun = true;
            stunUntil = Mathf.Max(stunUntil, Time.time + stunDuration);
        }

        ApplyKnockbackImpulse(knockbackImpulse);
    }

    public void SetInvulnerable(float duration)
    {
        ApplyInvulnerability(duration);

        // 회피는 내 클라이언트에서 시작되므로, 판정 권한자가 모르면 무적이 무시된다.
        if (network == null)
            return;
        try
        {
            network.ReportInvulnerability(duration);
        }
        catch (Exception error)
        {
            Debug.LogException(error, this);
        }
    }

    /// <summary>네트워크로 전달받은 무적을 적용한다(다시 알리지 않는다).</summary>
    public void ApplyInvulnerability(float duration)
    {
        invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + Mathf.Max(0f, duration));
    }

    /// <summary>서버가 복제한 기절 상태를 그대로 반영한다.</summary>
    public void MirrorStun(bool stunned)
    {
        if (IsStunned && !stunned)
            EndStun();
        else
            IsStunned = stunned;
    }

    /// <summary>서버가 임펄스를 지시했을 때 소유자가 실제로 밀리는 지점.</summary>
    public void ApplyKnockbackImpulse(Vector3 impulse)
    {
        if (rb != null && !rb.isKinematic)
            rb.AddForce(impulse, ForceMode.Impulse);
    }

    public void NotifyEvaded()
    {
        LastEvadeTime = Time.time;
        GetComponent<PowerGauge>()?.TryAdd(PowerGaugeGainSource.Evade);
    }

    public bool CanUseGrabAction(GameplayInputAction action, float now)
    {
        return grabControl.CanUse(action, now);
    }

    public bool TryEscapeGrab()
    {
        return IsHeld && activeGrab != null && activeGrab.Release();
    }

    public void BeginHolding(float now, float cancelDelay, float movementMultiplier)
    {
        grabControl.BeginHolding(now, cancelDelay, movementMultiplier);
    }

    public void BeginHeld(GrabController grab)
    {
        grabControl.BeginHeld();
        activeGrab = grab;
    }

    public void ClearGrabState(GrabController expectedGrab = null)
    {
        if (expectedGrab != null && activeGrab != expectedGrab)
            return;

        grabControl.Clear();
        activeGrab = null;
    }

    /// <summary>기절 등 상태를 초기화한다(킥오프 리셋용).</summary>
    public void ResetForMatch(MatchResetScope scope)
    {
        if (scope == MatchResetScope.Kickoff)
            ResetState();
    }

    public void ResetState()
    {
        IsStunned = false;
        managesOwnStun = false;
        stunUntil = -999f;
        invulnerableUntil = -999f;
        stunProtectedUntil = -999f;
        ClearGrabState();
    }
}
