using System;
using UnityEngine;

/// <summary>
/// 한 선수의 공 다루기(획득/드리블/패스/슛)를 담당한다.
///
/// 온라인 경기에서는 공을 실제로 바꾸는 일은 서버만 한다(BallController가 막는다).
/// 내가 조종하는 선수라면 "슛했다/패스했다" 같은 의도만 서버로 보내고(주입된 IPlayerBallNetwork),
/// 서버가 그 의도대로 공을 처리한 뒤 결과를 모두에게 복제한다.
///
/// 차지 게이지처럼 눈으로 보이는 값은 응답을 기다리면 답답하므로 로컬에서도 같이 굴린다.
/// 이때 공을 건드리는 부분은 어차피 권한 검사에서 막히므로 상태가 어긋나지 않는다.
/// </summary>
[RequireComponent(typeof(CharacterState))]
public class PlayerBallHandler : MonoBehaviour, IMatchResettable
{
    public static PlayerBallHandler CurrentOwner =>
        BallController.ActiveBall != null ? BallController.ActiveBall.CurrentOwner : null;

    [Header("References")]
    [SerializeField] private Rigidbody ballRb;

    [Header("Config")]
    [SerializeField] private BallConfig config;
    [SerializeField] private bool startWithBall = false;

    [Header("Effects")]
    [SerializeField] private GameObject shootEffectPrefab;

    private CharacterState state;
    private CharacterAnimator anim;
    private Rigidbody ownerBody;
    private ThirdPersonActionCamera actionCamera;
    private BallController ball;
    private BallPossessionController possession;
    private BallInteractionController interaction;
    private BallConfig runtimeConfig;
    private IPlayerBallNetwork network;
    private bool lastSentSprintHeld;   // 클라: 마지막으로 서버에 보낸 스프린트 상태
    private bool lastSentBurstSprint;
    private bool serverSprintHeld;     // 서버: 원격 선수가 스프린트를 누르고 있는지
    private bool serverBurstSprint;

    /// <summary>내가 조종하지만 공 권한자는 아닌 경우 — 의도를 권한자로 보내야 한다.</summary>
    private bool ForwardsToServer => network != null && network.ForwardsActions;
    private bool CanInteract => isActiveAndEnabled && GameManager.PlayActive && (state == null || !state.IsStunned);

    public bool HasBall => possession != null && possession.HasBall;
    public uint PossessionRevision => ball != null ? ball.PossessionRevision : 0;
    public bool IsWithinAcquireRange => possession != null && possession.IsWithinAcquireRange;
    public bool IsCharging => interaction != null && interaction.IsCharging;
    public float ChargeAmount01 => interaction != null ? interaction.ChargeAmount01(Time.time) : 0f;
    public bool LastShotWasFirstTouch { get; private set; }

    private BallConfig Config
    {
        get
        {
            if (config == null)
            {
                if (runtimeConfig == null)
                    runtimeConfig = ScriptableObject.CreateInstance<BallConfig>();
                return runtimeConfig;
            }

            return config;
        }
    }

    private void Awake()
    {
        state = GetComponent<CharacterState>();
        anim = GetComponent<CharacterAnimator>();
        ownerBody = GetComponent<Rigidbody>();

        if (Camera.main != null)
            actionCamera = Camera.main.GetComponent<ThirdPersonActionCamera>();

        ball = ResolveBallController();
        possession = new BallPossessionController(this, ball, Config);
        interaction = new BallInteractionController(possession, Config);

        if (ball == null)
            Debug.LogWarning("[PlayerBallHandler] Ball Rigidbody is not assigned.", this);
    }

    /// <summary>온라인 공 동작 경로를 주입한다. null이면 오프라인으로 돌아간다.</summary>
    public void SetNetwork(IPlayerBallNetwork value) => network = value;

    private void Start()
    {
        possession.AcquireInitial(startWithBall);
    }

    private void Update()
    {
        if (ball == null)
            return;

        RefreshRemoteSprintDirection();

        bool canInteract = CanInteract;
        if (!ball.HasAuthority)
        {
            if (!canInteract || !HasBall)
                interaction.CancelAll();
            return;
        }

        Vector3 sprintTouchImpulse;
        interaction.TryTick(Time.time, canInteract, transform.forward, out sprintTouchImpulse);

        if (!canInteract)
            return;

        possession.TryAcquire(Time.time, true);
    }

    private void LateUpdate()
    {
        if (HasBall)
            ball.MoveToDribblePosition(this, transform.TransformPoint(Config.Dribble.offset));
    }

    public void Shoot()
    {
        Shoot(transform.forward);
    }

    public void Shoot(Vector3 actionDirection)
    {
        if (ForwardsToServer)
        {
            if (!HasBall)
                return;

            // 슛 모션은 서버 응답을 기다리지 않고 바로 보여준다.
            SendBallAction(BallActionKind.Shoot, actionDirection);
            PlayKickAnimation();
            return;
        }

        if (!HasBall)
            return;

        interaction.CancelAll();
        FireShot(Config.Shot.shootForce, CaptureShotDirection(actionDirection, transform.forward));
    }

    public void StartCharge()
    {
        StartCharge(transform.forward);
    }

    public void StartCharge(Vector3 actionDirection)
    {
        StartCharge(BallChargeAction.Shot);
    }

    public void ReleaseCharge()
    {
        ReleaseCharge(BallChargeAction.Shot, transform.forward);
    }

    public void StartCharge(BallChargeAction action)
    {
        if (interaction != null && interaction.TryStartCharge(Time.time, action) && ForwardsToServer)
            SendBallAction(ToChargeStartKind(action), transform.forward);
    }

    public void ReleaseCharge(BallChargeAction action, Vector3 releaseDirection)
    {
        if (ForwardsToServer)
        {
            if (HasBall && IsCharging)
            {
                SendBallAction(ToChargeReleaseKind(action), releaseDirection);
                PlayKickAnimation();
            }
            interaction?.CancelCharge(); // 로컬 게이지도 같이 내린다
            return;
        }

        Vector3 impulse;
        if (interaction != null && interaction.TryReleaseCharge(Time.time, action, releaseDirection, transform.forward, out impulse))
        {
            bool shot = action == BallChargeAction.Shot;
            if (shot)
                ApplyShotReleaseModifiers(impulse);
            PresentCommittedKick(CaptureShotDirection(impulse, transform.forward), shot);
        }
    }

    public void CancelCharge()
    {
        if (ForwardsToServer && HasBall && IsCharging)
            SendBallAction(BallActionKind.CancelCharge, transform.forward);

        if (interaction != null)
            interaction.CancelCharge();
    }

    public void SetSprintDribbleInput(bool held, Vector3 actionDirection, bool burstSprint = false)
    {
        // 매 프레임 방향까지 보내면 낭비라, 눌림/폭발 상태가 바뀔 때만 알린다.
        // 서버는 복제된 캐릭터 방향을 대신 쓴다.
        if (ForwardsToServer && (held != lastSentSprintHeld || burstSprint != lastSentBurstSprint))
        {
            lastSentSprintHeld = held;
            lastSentBurstSprint = burstSprint;
            SendBallAction(ResolveSprintKind(held, burstSprint), actionDirection);
        }

        if (interaction != null)
            interaction.SetSprintInput(held, actionDirection, burstSprint);
    }

    public void Pass(Vector3 actionDirection)
    {
        TryPass(actionDirection);
    }

    public bool TryPowerLobPass(Vector3 actionDirection)
    {
        if (!HasBall || interaction == null)
            return false;

        if (ForwardsToServer)
        {
            SendBallAction(BallActionKind.LobPass, actionDirection);
            PlayKickAnimation();
            return true;
        }

        Vector3 impulse;
        bool passed = interaction.TryPowerLobPass(Time.time, actionDirection, transform.forward, out impulse);
        if (passed)
            PresentCommittedKick(CaptureShotDirection(impulse, transform.forward), shot: false);
        return passed;
    }

    public bool TryPerformOneTouch(OneTouchIntent intent, Vector3 actionDirection)
    {
        if (!HasBall)
            return false;

        switch (intent)
        {
            case OneTouchIntent.Pass:
                return TryPass(actionDirection);
            case OneTouchIntent.Shot:
                Shoot(actionDirection);
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// 원격 선수의 스프린트 드리블 방향을 서버에서 매 프레임 갱신한다.
    /// 눌림 상태만 RPC로 받기 때문에, 방향은 복제된 캐릭터가 바라보는 쪽을 그대로 쓴다.
    /// </summary>
    private void RefreshRemoteSprintDirection()
    {
        if (interaction == null) return;
        if (network == null || !network.RefreshesRemoteSprint) return;

        interaction.SetSprintInput(serverSprintHeld, transform.forward, serverBurstSprint);
    }

    private static BallActionKind ResolveSprintKind(bool held, bool burstSprint)
    {
        if (!held) return BallActionKind.SprintDribbleOff;
        return burstSprint ? BallActionKind.SprintDribbleBurstOn : BallActionKind.SprintDribbleOn;
    }

    private static BallActionKind ToChargeStartKind(BallChargeAction action) =>
        action == BallChargeAction.Pass ? BallActionKind.StartChargePass : BallActionKind.StartChargeShot;

    private static BallActionKind ToChargeReleaseKind(BallChargeAction action) =>
        action == BallChargeAction.Pass ? BallActionKind.ReleaseChargePass : BallActionKind.ReleaseChargeShot;

    private void SendBallAction(BallActionKind kind, Vector3 direction)
    {
        if (network == null || ball == null)
            return;
        try
        {
            network.SendAction(kind, direction, ball.PossessionRevision);
        }
        catch (Exception error)
        {
            // 전송 실패는 이 입력 하나만 잃는다. 공 상태는 권한자가 정하므로 로컬에서 바꾸지 않는다.
            Debug.LogException(error, this);
        }
    }

    /// <summary>
    /// 서버가 클라이언트의 요청대로 공 동작을 실행한다.
    /// 여기서는 이미 서버이므로 각 메서드가 그대로 실제 처리를 한다.
    /// </summary>
    public void ExecuteRequestedAction(BallActionKind kind, Vector3 direction, uint possessionRevision)
    {
        if (ball == null || !ball.HasAuthority || !isActiveAndEnabled)
            return;

        // Sprint input can arrive before the player acquires the ball.
        bool isSprintInput = kind == BallActionKind.SprintDribbleOn
            || kind == BallActionKind.SprintDribbleBurstOn || kind == BallActionKind.SprintDribbleOff;
        if (!isSprintInput && (!CanInteract || !OwnsPossession(possessionRevision)))
            return;

        switch (kind)
        {
            case BallActionKind.Shoot: Shoot(direction); break;
            case BallActionKind.Pass: Pass(direction); break;
            case BallActionKind.LobPass: TryPowerLobPass(direction); break;
            case BallActionKind.StartChargeShot: StartCharge(BallChargeAction.Shot); break;
            case BallActionKind.StartChargePass: StartCharge(BallChargeAction.Pass); break;
            case BallActionKind.ReleaseChargeShot: ReleaseCharge(BallChargeAction.Shot, direction); break;
            case BallActionKind.ReleaseChargePass: ReleaseCharge(BallChargeAction.Pass, direction); break;
            case BallActionKind.CancelCharge: CancelCharge(); break;
            case BallActionKind.SprintDribbleOn:
                serverSprintHeld = true; serverBurstSprint = false;
                SetSprintDribbleInput(true, direction);
                break;
            case BallActionKind.SprintDribbleBurstOn:
                serverSprintHeld = true; serverBurstSprint = true;
                SetSprintDribbleInput(true, direction, burstSprint: true);
                break;
            case BallActionKind.SprintDribbleOff:
                serverSprintHeld = false; serverBurstSprint = false;
                SetSprintDribbleInput(false, direction);
                break;
        }
    }

    public void PlayOneTouchWhiff() => PlayKickAnimation();

    private bool TryPass(Vector3 actionDirection)
    {
        if (!HasBall || interaction == null)
            return false;

        if (ForwardsToServer)
        {
            SendBallAction(BallActionKind.Pass, actionDirection);
            PlayKickAnimation();
            return true;
        }

        Vector3 impulse;
        bool passed = interaction.TryPass(Time.time, actionDirection, transform.forward, out impulse);
        if (passed)
            PresentCommittedKick(CaptureShotDirection(impulse, transform.forward), shot: false);
        return passed;
    }

    public void ForceRelease(Vector3 impulse)
    {
        if (interaction != null)
            interaction.CancelAll();
        ReleaseWithImpulse(impulse);
    }

    public bool OwnsPossession(uint revision) => HasBall && PossessionRevision == revision;

    public void CancelLocalBallCharge() => interaction?.CancelCharge();

    public static Vector3 CaptureShotDirection(Vector3 actionDirection, Vector3 fallbackForward)
    {
        return BallInteractionController.CaptureDirection(actionDirection, fallbackForward);
    }

    private void OnDisable()
    {
        ResetBallInput();
        possession?.ClearIfOwner();
    }

    public void ResetForMatch(MatchResetScope scope)
    {
        if (scope == MatchResetScope.Kickoff)
            ResetBallInput();
    }

    public void ResetBallInput()
    {
        lastSentSprintHeld = lastSentBurstSprint = false;
        serverSprintHeld = serverBurstSprint = false;
        if (interaction != null)
            interaction.CancelAll();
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

    public static void ClearPossession()
    {
        BallController.ClearActiveOwner();
    }

    private BallController ResolveBallController()
    {
        if (ballRb == null)
        {
            GameObject ballGo = GameObject.Find("Ball");
            if (ballGo != null)
                ballRb = ballGo.GetComponent<Rigidbody>();
        }

        if (ballRb != null)
            return ballRb.GetComponent<BallController>() ?? ballRb.gameObject.AddComponent<BallController>();

        return BallController.ActiveBall;
    }

    private void FireShot(float force, Vector3 direction)
    {
        if (!HasBall)
            return;

        float resolvedForce = ResolveShotForce(force);
        Vector3 impulse = direction * resolvedForce;
        if (!ReleaseWithImpulse(impulse))
            return;

        ApplyShotMotion(resolvedForce);
        PresentCommittedKick(direction, shot: true);
    }

    /// <summary>
    /// 슛 연출(모션/이펙트/소리/카메라 흔들림)을 재생한다.
    /// 온라인에서는 서버만 슛을 처리하므로, 서버가 모든 클라에 재생을 알린다.
    /// </summary>
    private void PresentCommittedKick(Vector3 direction, bool shot)
    {
        if (!TryBroadcastKick(direction, shot))
            PlayCommittedKickLocal(direction, shot, playAnimation: true);
    }

    private bool TryBroadcastKick(Vector3 direction, bool shot)
    {
        if (network == null)
            return false;
        try
        {
            return network.TryBroadcastKick(direction, shot);
        }
        catch (Exception error)
        {
            // 공은 이미 찼다. 방송이 실패하면 적어도 이 화면에서는 연출을 보여준다.
            Debug.LogException(error, this);
            return false;
        }
    }

    private void PlayKickAnimation() => anim?.PlayShoot();

    public void PlayCommittedKickLocal(Vector3 direction, bool shot, bool playAnimation)
    {
        if (playAnimation)
            PlayKickAnimation();
        if (!shot)
            return;

        if (shootEffectPrefab != null && ball != null)
            Instantiate(shootEffectPrefab, ball.transform.position, Quaternion.LookRotation(direction));
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayShoot();
        if (actionCamera != null && (network == null || network.IsLocalViewer))
            actionCamera.PlayShootShake();
    }

    private bool ReleaseWithImpulse(Vector3 impulse)
    {
        return possession.Release(Time.time, impulse);
    }

    private float ResolveShotForce(float force)
    {
        LastShotWasFirstTouch = possession != null && Time.time - possession.LastAcquireTime <= Config.FirstTouchWindow;
        return LastShotWasFirstTouch ? force * Config.FirstTouchBonus : force;
    }

    private void ApplyShotReleaseModifiers(Vector3 baseImpulse)
    {
        float baseForce = baseImpulse.magnitude;
        if (baseForce <= 0.0001f) return;

        float resolvedForce = ResolveShotForce(baseForce);
        if (resolvedForce > baseForce)
            ball.AddReleaseImpulse(baseImpulse.normalized * (resolvedForce - baseForce));
        ApplyShotMotion(resolvedForce);
    }

    private void ApplyShotMotion(float force)
    {
        if (ball == null) return;

        ball.AddReleaseImpulse(Vector3.up * (force * Config.ShotLoftPerForce));
        if (ownerBody != null)
        {
            Vector3 inheritedVelocity = ownerBody.linearVelocity;
            if (TryGetRemoteVelocity(out Vector3 remoteVelocity))
                inheritedVelocity = remoteVelocity;
            inheritedVelocity.y = 0f;
            ball.AddReleaseVelocity(inheritedVelocity * Config.ShotMomentumInherit);
        }
    }

    private bool TryGetRemoteVelocity(out Vector3 velocity)
    {
        velocity = default;
        if (network == null)
            return false;
        try
        {
            return network.TryGetRemoteVelocity(out velocity);
        }
        catch (Exception error)
        {
            // 관성을 못 실어도 슛은 나간다.
            Debug.LogException(error, this);
            velocity = default;
            return false;
        }
    }
}
