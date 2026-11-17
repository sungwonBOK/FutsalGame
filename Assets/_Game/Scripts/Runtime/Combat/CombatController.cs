using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 펀치와 슬라이딩 태클을 담당한다.
///
/// 온라인 경기에서는 "누가 맞았는가"를 서버가 정한다.
/// 각자 클라이언트가 자기 화면 기준으로 판정하면 서로 다른 결과가 나오기 때문이다.
///  - 모션과 대시는 조작한 본인이 바로 실행한다(반응이 늦으면 조작감이 나빠지고, 이동은 본인 권한이다).
///  - 맞았는지 판정과 그 결과(기절/넉백/공 뺏기)는 서버만 처리한다.
///  - 연출(이펙트/소리/카메라 흔들림)은 서버가 모두에게 재생시킨다.
/// 오프라인 플레이에서는 전부 로컬에서 그대로 처리된다.
///
/// 내가 시작하는 동작(펀치/크로스/태클/파워스턴)을 어디서 판정하고 누가 연출할지는
/// <see cref="ICombatAuthority"/>가 정한다. 이 클래스는 쿨다운, 대상 탐색, 피격 적용만 한다.
/// 직접 P2P로 받은 판정 요청 처리와 잡기는 아직 이 클래스에 남아 있다.
/// </summary>
[RequireComponent(typeof(CharacterState))]
[RequireComponent(typeof(CharacterMotor))]
public class CombatController : MonoBehaviour, ICombatLocalEffects, IMatchResettable
{
    [Header("Config")]
    [SerializeField] private CombatConfig config;

    [Header("Effects")]
    [SerializeField] private GameObject hitEffectPrefab;
    [SerializeField] private GameObject slideDustPrefab;

    private CharacterState state;
    private CharacterMotor motor;
    private CharacterLocomotion locomotion;
    private CharacterAnimator anim;
    private GrabController grab;
    private DefenseController defense;
    private ThirdPersonActionCamera actionCamera;
    private CombatConfig runtimeConfig;
    private ICombatAuthority injectedAuthority;
    private OfflineCombatAuthority offlineAuthority;

    /// <summary>동작 판정 경로와 연출 책임. 주입이 없으면 오프라인 처리.</summary>
    private ICombatAuthority Authority => injectedAuthority ?? (offlineAuthority ??= new OfflineCombatAuthority(this));

    /// <summary>온라인 권한을 주입한다. null이면 오프라인 처리로 되돌린다.</summary>
    public void SetAuthority(ICombatAuthority authority) => injectedAuthority = authority;

    public float TackleActiveTime => Config.Tackle.activeTime;

    private readonly CombatActionCooldownTracker actionCooldowns = new CombatActionCooldownTracker();
    private readonly CombatActionCooldownTracker confirmedAiContactCooldowns = new CombatActionCooldownTracker();
    private float lastSlideTime = -999f;
    private float lastConfirmedAiTackle = -999f;
    private float slideActiveUntil = -999f;
    private readonly HashSet<CharacterState> hitThisSlide = new HashSet<CharacterState>();
    private static readonly Collider[] overlapBuffer = new Collider[16];

    /// <summary>전투 수치. 에셋이 지정되지 않으면 기본값 인스턴스를 쓴다.</summary>
    public CombatConfig Config
    {
        get
        {
            if (config == null)
            {
                if (runtimeConfig == null)
                    runtimeConfig = ScriptableObject.CreateInstance<CombatConfig>();
                return runtimeConfig;
            }

            return config;
        }
    }

    public float PunchCooldown => Config.TryGetAction(CombatActionId.BasicPunch, out CombatActionDefinition basicPunch)
        ? basicPunch.cooldown
        : Config.Punch.cooldown;
    public float CrossPunchCooldown => Config.TryGetAction(CombatActionId.CrossPunch, out CombatActionDefinition crossPunch)
        ? crossPunch.cooldown
        : 0f;
    public float SlideCooldown => Config.Tackle.cooldown;
    public float PunchRemaining => actionCooldowns.GetRemaining(CombatActionId.BasicPunch, Time.time, PunchCooldown);
    public float CrossPunchRemaining => actionCooldowns.GetRemaining(CombatActionId.CrossPunch, Time.time, CrossPunchCooldown);
    public float SlideRemaining => Mathf.Max(0f, SlideCooldown - (Time.time - lastSlideTime));
    public float PunchCooldown01 => Mathf.Clamp01(PunchRemaining / Mathf.Max(0.0001f, PunchCooldown));
    public float SlideCooldown01 => Mathf.Clamp01(SlideRemaining / Mathf.Max(0.0001f, SlideCooldown));
    public bool IsPunchReady => PunchRemaining <= 0f;
    public bool IsCrossPunchReady => CrossPunchRemaining <= 0f;
    public bool IsSlideReady => SlideRemaining <= 0f;
    public bool IsSliding => Time.time < slideActiveUntil;
    public float LastPunchRejectedTime { get; private set; } = -999f;
    public float LastSlideRejectedTime { get; private set; } = -999f;

    private void Awake()
    {
        state = GetComponent<CharacterState>();
        motor = GetComponent<CharacterMotor>();
        locomotion = GetComponent<CharacterLocomotion>();
        anim = GetComponent<CharacterAnimator>();
        grab = GetComponent<GrabController>();
        if (grab == null)
            grab = gameObject.AddComponent<GrabController>();
        defense = GetComponent<DefenseController>();
        if (defense == null)
            defense = gameObject.AddComponent<DefenseController>();

        if (Camera.main != null)
            actionCamera = Camera.main.GetComponent<ThirdPersonActionCamera>();
    }

    private void OnDestroy()
    {
        if (runtimeConfig != null)
        {
            if (Application.isPlaying)
                Destroy(runtimeConfig);
            else
                DestroyImmediate(runtimeConfig);
        }
    }

    public void Punch()
    {
        Punch(transform.forward);
    }

    public bool TryPunch(Vector3 actionDirection)
    {
        if (state != null && (state.IsStunned || state.IsGrabRestricted))
            return false;
        if (locomotion != null && locomotion.IsDodging)
            return false;
        if (!Config.TryGetAction(CombatActionId.BasicPunch, out _) || !IsPunchReady)
            return false;

        Punch(actionDirection);
        return true;
    }

    public bool TryPowerStun(Vector3 actionDirection)
    {
        if (state != null && (state.IsStunned || state.IsGrabRestricted))
            return false;
        if (locomotion != null && locomotion.IsDodging)
            return false;

        Vector3 lockedDirection = ResolveCombatDirection(actionDirection);
        // 호스트 요청에도 보정된 방향을 보낸다(기존 동작 유지).
        CombatSubmitResult result = Authority.Submit(CombatActionKind.PowerStun, lockedDirection, lockedDirection);
        if (result != CombatSubmitResult.ResolveHere)
            return result == CombatSubmitResult.HandledElsewhere;

        return TryApplyPowerStunHere(lockedDirection);
    }

    private bool TryApplyPowerStunHere(Vector3 lockedDirection)
    {
        if (!TryFindPowerStunTarget(lockedDirection, out CharacterState target))
            return false;

        return Hit(target, CombatActionKind.PowerStun) == CombatHitOutcome.Hit;
    }

    public void Punch(Vector3 actionDirection)
    {
        if (state != null && (state.IsStunned || state.IsGrabRestricted))
            return;
        if (locomotion != null && locomotion.IsDodging)
            return;

        if (!Config.TryGetAction(CombatActionId.BasicPunch, out CombatActionDefinition punch))
            return;
        if (!actionCooldowns.TryConsume(CombatActionId.BasicPunch, Time.time, punch.cooldown))
        {
            LastPunchRejectedTime = Time.time;
            return;
        }

        Vector3 lockedDirection = ResolveCombatDirection(actionDirection);
        if (Authority.Submit(CombatActionKind.Punch, lockedDirection, actionDirection) != CombatSubmitResult.ResolveHere)
            return;

        Vector3 center = transform.position + lockedDirection * punch.range;
        int count = Physics.OverlapSphereNonAlloc(center, punch.radius, overlapBuffer);
        CharacterState nearest = null;
        float nearestDistanceSq = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            Collider c = overlapBuffer[i];
            CharacterState victim = c.GetComponentInParent<CharacterState>();
            if (victim == null || victim == state)
                continue;

            float distanceSq = (victim.transform.position - center).sqrMagnitude;
            if (distanceSq < nearestDistanceSq)
            {
                nearest = victim;
                nearestDistanceSq = distanceSq;
            }
        }

        if (nearest != null)
            Hit(nearest, CombatActionKind.Punch);
    }

    public void CrossPunch(Vector3 actionDirection)
    {
        if (state != null && (state.IsStunned || state.IsGrabRestricted))
            return;
        if (locomotion != null && locomotion.IsDodging)
            return;

        if (!Config.TryGetAction(CombatActionId.CrossPunch, out CombatActionDefinition crossPunch))
            return;
        if (!actionCooldowns.TryConsume(CombatActionId.CrossPunch, Time.time, crossPunch.cooldown))
            return;

        Vector3 lockedDirection = ResolveCombatDirection(actionDirection);

        if (Authority.Submit(CombatActionKind.CrossPunch, lockedDirection, actionDirection) != CombatSubmitResult.ResolveHere)
            return;

        Vector3 center = transform.position + lockedDirection * crossPunch.range;
        int count = Physics.OverlapSphereNonAlloc(center, crossPunch.radius, overlapBuffer);
        CharacterState nearest = null;
        float nearestDistanceSq = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            Collider c = overlapBuffer[i];
            CharacterState victim = c.GetComponentInParent<CharacterState>();
            if (victim == null || victim == state)
                continue;

            float distanceSq = (victim.transform.position - center).sqrMagnitude;
            if (distanceSq < nearestDistanceSq)
            {
                nearest = victim;
                nearestDistanceSq = distanceSq;
            }
        }

        if (nearest != null)
            Hit(nearest, CombatActionKind.CrossPunch);
    }

    public bool TryCrossPunch(Vector3 actionDirection)
    {
        if (state != null && (state.IsStunned || state.IsGrabRestricted))
            return false;
        if (locomotion != null && locomotion.IsDodging)
            return false;
        if (!Config.TryGetAction(CombatActionId.CrossPunch, out _) || !IsCrossPunchReady)
            return false;

        CrossPunch(actionDirection);
        return true;
    }

    public void SlideTackle()
    {
        SlideTackle(transform.forward);
    }

    public bool TrySlideTackle(Vector3 actionDirection)
    {
        if (state != null && (state.IsStunned || state.IsGrabRestricted))
            return false;
        if (locomotion != null && locomotion.IsDodging)
            return false;
        if (!IsSlideReady)
            return false;

        SlideTackle(actionDirection);
        return true;
    }

    public void SlideTackle(Vector3 actionDirection)
    {
        if (state != null && (state.IsStunned || state.IsGrabRestricted))
            return;
        if (locomotion != null && locomotion.IsDodging)
            return;

        CombatConfig.TackleSettings tackle = Config.Tackle;
        if (Time.time - lastSlideTime < tackle.cooldown)
        {
            LastSlideRejectedTime = Time.time;
            return;
        }

        Vector3 lockedDirection = ResolveCombatDirection(actionDirection);
        lastSlideTime = Time.time;

        slideActiveUntil = Time.time + tackle.activeTime;
        hitThisSlide.Clear();
        // 대시는 이동이라 소유자만 실제로 움직인다(비소유 인스턴스는 모터가 꺼져 있어 무시된다).
        motor.Dash(lockedDirection * Config.TackleVelocity, tackle.activeTime);

        // 접촉 판정은 FixedUpdate에서 Authority.CanResolveHits가 허용할 때만 한다.
        // 게스트라면 호스트도 같은 슬라이딩 창을 열도록 요청이 전송된다.
        Authority.Submit(CombatActionKind.SlideTackle, lockedDirection, actionDirection);
    }

    /// <summary>전투 동작 연출(모션/먼지)을 이 클라이언트에서만 재생한다(판정 없음).</summary>
    public void PlayActionPresentationLocal(CombatActionKind kind)
    {
        if (anim == null && kind != CombatActionKind.SlideTackle)
            return;

        switch (kind)
        {
            case CombatActionKind.Punch:
                anim.PlayPunch();
                return;

            case CombatActionKind.CrossPunch:
                anim.PlayCrossPunch();
                return;

            default:
                if (anim != null) anim.PlaySlide();
                PlaySlideDustLocal();
                return;
        }
    }

    private void FixedUpdate()
    {
        // 슬라이딩 도중의 접촉 판정도 서버만 한다.
        if (!Authority.CanResolveHits)
            return;

        if (Time.time >= slideActiveUntil)
            return;

        int count = Physics.OverlapSphereNonAlloc(transform.position, Config.Tackle.hitRadius, overlapBuffer);
        for (int i = 0; i < count; i++)
        {
            Collider c = overlapBuffer[i];
            CharacterState victim = c.GetComponentInParent<CharacterState>();
            if (victim != null && victim != state && !hitThisSlide.Contains(victim))
            {
                if (Hit(victim, CombatActionKind.SlideTackle) != CombatHitOutcome.Evaded)
                    hitThisSlide.Add(victim);
            }
        }
    }

    public void ResetForMatch(MatchResetScope scope)
    {
        if (scope == MatchResetScope.Kickoff)
            ResetCombatState();
    }

    public void ResetCombatState()
    {
        actionCooldowns.Clear();
        confirmedAiContactCooldowns.Clear();
        lastSlideTime = -999f;
        lastConfirmedAiTackle = -999f;
        slideActiveUntil = -999f;
        hitThisSlide.Clear();
        grab?.Release();
    }

    public bool TryGrab(Vector3 actionDirection)
    {
        if (state == null || state.IsStunned || state.IsGrabRestricted || locomotion != null && locomotion.IsDodging)
            return false;

        Vector3 lockedDirection = ResolveCombatDirection(actionDirection);
        switch (Authority.Submit(CombatActionKind.Grab, lockedDirection, actionDirection))
        {
            case CombatSubmitResult.HandledElsewhere: return true;
            case CombatSubmitResult.Rejected: return false;
        }

        return grab != null && grab.TryStart(Config.Grab, lockedDirection);
    }

    public bool TryCancelGrab()
    {
        bool cancelled = grab != null && grab.TryCancel();
        if (cancelled)
            Authority.NotifyGrabCancelled();
        return cancelled;
    }

    public bool TryEscapeGrab(Vector3 actionDirection)
    {
        if (state != null && state.IsHeld && !Authority.AllowsLocalGrabEscape)
            return false;

        if (state == null || !state.TryEscapeGrab())
            return false;

        return locomotion != null && locomotion.TryDodge(actionDirection);
    }

    public bool TryStartDefense()
    {
        return defense != null && defense.TryStartDefense();
    }

    public bool IsGrabRestricted => state != null && state.IsGrabRestricted;
    public bool IsHoldingGrab => state != null && state.IsHolding;
    public bool IsHeldByGrab => state != null && state.IsHeld;

    /// <summary>
    /// 다른 프로세스가 확인한 접촉(호스트가 확인한 사람 → AI 타격)을 이 공격자의 피격으로 적용한다.
    /// 공격자 상태와 쿨다운을 검사하므로, 같은 동작 요청이 연달아 와도 한 번만 맞는다.
    /// 쿨다운은 <see cref="ResetCombatState"/>에서 함께 초기화된다.
    /// </summary>
    /// <returns>피격이 적용되면 true.</returns>
    public bool TryResolveConfirmedContact(CharacterState target, CombatActionKind kind)
    {
        if (target == null
            || kind != CombatActionKind.Punch && kind != CombatActionKind.SlideTackle && kind != CombatActionKind.CrossPunch
            || state == null || state.IsStunned || state.IsGrabRestricted || (locomotion != null && locomotion.IsDodging))
        {
            return false;
        }

        if (kind == CombatActionKind.SlideTackle)
        {
            if (Time.time - lastConfirmedAiTackle < SlideCooldown)
                return false;
            lastConfirmedAiTackle = Time.time;
        }
        else if (!confirmedAiContactCooldowns.TryConsume(
            kind == CombatActionKind.CrossPunch ? CombatActionId.CrossPunch : CombatActionId.BasicPunch,
            Time.time, kind == CombatActionKind.CrossPunch ? CrossPunchCooldown : PunchCooldown))
        {
            return false;
        }

        return Hit(target, kind) == CombatHitOutcome.Hit;
    }

    /// <summary>다른 플레이어가 판정한 피격을 이 선수 자신에게 적용한다(직접 P2P에서 방어자 쪽).</summary>
    public void ApplyHitToSelf(Vector3 attackerOrigin, in CombatHitProfile profile)
    {
        CombatHitRules.GetHitGeometry(
            transform.position, attackerOrigin, transform.forward,
            out Vector3 direction, out Vector3 hitPosition);
        if (profile.HasHitPresentation)
            PlayHitPresentationLocal(hitPosition, direction, involvesLocalPlayer: true);

        state.ApplySelfResolvedHit(direction * profile.KnockbackForce, profile.StunDuration);
    }

    /// <summary>슬라이딩 먼지만 이 클라이언트에서 재생한다.</summary>
    public void PlaySlideDustLocal()
    {
        if (slideDustPrefab != null)
            Instantiate(slideDustPrefab, transform.position + Vector3.down, Quaternion.identity, transform);
    }

    public static Vector3 CorrectActionDirectionTowardTarget(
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

    private Vector3 ResolveCombatDirection(Vector3 requestedDirection)
    {
        Vector3 direction = CharacterMovementUtility.NormalizePlanar(requestedDirection);
        if (direction.sqrMagnitude < 0.0001f)
            direction = CharacterMovementUtility.ResolveActionDirection(false, Vector3.zero, transform.forward);

        CharacterState target = FindForwardAssistTarget(direction);
        if (target == null)
            return direction;

        CombatConfig.AssistSettings assist = Config.Assist;
        return CorrectActionDirectionTowardTarget(
            transform.position,
            direction,
            target.transform.position,
            assist.forwardAutoAimAngle,
            assist.forwardAutoAimStrength);
    }

    private CharacterState FindForwardAssistTarget(Vector3 direction)
    {
        CombatConfig.AssistSettings assist = Config.Assist;
        Collider[] cols = Physics.OverlapSphere(transform.position, Mathf.Max(0.01f, assist.forwardAutoAimRange));
        CharacterState best = null;
        float bestAngle = float.PositiveInfinity;

        foreach (Collider c in cols)
        {
            CharacterState candidate = c.GetComponentInParent<CharacterState>();
            if (candidate == null || candidate == state)
                continue;

            Vector3 toCandidate = candidate.transform.position - transform.position;
            toCandidate.y = 0f;
            if (toCandidate.sqrMagnitude < 0.0001f)
                continue;

            float angle = Vector3.Angle(direction, toCandidate.normalized);
            if (angle <= assist.forwardAutoAimAngle && angle < bestAngle)
            {
                best = candidate;
                bestAngle = angle;
            }
        }

        return best;
    }

    // 이 클라이언트가 판정할 때(오프라인/호스트) 공격자 쪽에서 피격을 적용한다.
    private CombatHitOutcome Hit(CharacterState victim, CombatActionKind kind)
    {
        if (!CombatHitRules.TryGetProfile(Config, kind, out CombatHitProfile profile))
            return CombatHitOutcome.Evaded;

        CombatHitOutcome outcome = CombatHitRules.CheckDefense(
            profile, victim, victim.GetComponent<DefenseController>(), transform.position);
        if (outcome != CombatHitOutcome.Hit)
            return outcome;

        CombatHitRules.GetHitGeometry(
            victim.transform.position, transform.position, transform.forward,
            out Vector3 dir, out Vector3 hitPosition);
        if (profile.HasHitPresentation)
            Authority.PublishHit(victim, hitPosition, dir);

        PlayerBallHandler victimBall = victim.GetComponent<PlayerBallHandler>();
        if (profile.ReleasesBall && victimBall != null && victimBall.HasBall)
            ReleaseHitBall(victimBall, dir, profile.BallKnockbackForce);

        victim.ApplyHit(dir * profile.KnockbackForce, profile.StunDuration);
        if (profile.AwardsPower)
            Authority.AwardPower(profile.GainSource);
        return outcome;
    }

    public void AddPowerLocal(PowerGaugeGainSource source) => GetComponent<PowerGauge>()?.TryAdd(source);

    private static void ReleaseHitBall(PlayerBallHandler handler, Vector3 direction, float force) =>
        handler.ForceRelease(CombatHitRules.GetBallReleaseImpulse(direction, force));

    private bool TryFindPowerStunTarget(Vector3 direction, out CharacterState target)
    {
        target = null;
        if (!Config.TryGetAction(CombatActionId.BasicPunch, out CombatActionDefinition punch))
            return false;

        Vector3 center = transform.position + direction * punch.range;
        int count = Physics.OverlapSphereNonAlloc(center, punch.radius, overlapBuffer);
        float nearestDistanceSq = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            CharacterState candidate = overlapBuffer[i].GetComponentInParent<CharacterState>();
            if (candidate == null || candidate == state)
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

    /// <summary>
    /// 피격 연출을 이 클라이언트에서만 재생한다(연출 복제의 도착 지점).
    /// 이펙트와 소리는 누구의 싸움이든 보여주되, 카메라 흔들림은 내가 때렸거나 맞았을 때만 준다.
    /// 남들끼리 부딪힐 때마다 내 화면이 흔들리면 정신없기 때문이다.
    /// </summary>
    public void PlayHitPresentationLocal(Vector3 hitPosition, Vector3 hitDirection, bool involvesLocalPlayer)
    {
        if (hitEffectPrefab != null)
            Instantiate(hitEffectPrefab, hitPosition, Quaternion.LookRotation(-hitDirection));

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayHit();

        if (involvesLocalPlayer && actionCamera != null)
            actionCamera.PlayHitShake();
    }
}
