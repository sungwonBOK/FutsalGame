using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

/// <summary>
/// 네트워크로 스폰된 선수 한 명의 "정체성"(팀 / 사람인지 AI인지)을 담고,
/// 그에 맞춰 이 인스턴스에서 어떤 컴포넌트를 켜고 끌지 결정한다.
///
/// 권한 모델(하이브리드):
///  - 입력(PlayerInput)은 소유 클라이언트에서만 돈다. 다른 클라에서는 꺼두고 트랜스폼만 복제받는다.
///  - AI(SimpleAIController)는 서버에서만 돈다. AI도 결국 "입력을 만드는 쪽"이라 판단은 한 곳에서만 해야 한다.
///
/// 팀/AI 여부는 서버가 스폰 직후 NetworkVariable에 써서 모든 클라로 복제한다.
/// 클라는 값이 도착하는 시점이 한 틱 늦을 수 있으므로 OnValueChanged로도 다시 반영한다.
/// </summary>
/// <summary>클라이언트가 서버에 요청하는 공 동작의 종류.</summary>
[RequireComponent(typeof(NetworkObject))]
public class NetworkPlayerAgent : NetworkBehaviour, IKickoffResetRelay
{
    [Header("팀 색")]
    [Tooltip("팀 색을 입힐 렌더러. 비우면 자식 렌더러를 전부 사용한다.")]
    [SerializeField] private Renderer[] teamRenderers;
    [SerializeField] private Color blueTeamColor = new Color(0.25f, 0.5f, 1f);
    [SerializeField] private Color redTeamColor = new Color(1f, 0.3f, 0.3f);

    private readonly NetworkVariable<byte> team = new NetworkVariable<byte>(MatchSpawnPoints.TeamBlue);
    private readonly NetworkVariable<bool> controlledByAI = new NetworkVariable<bool>(false);

    // 서버가 Spawn() 전에 넣어두는 값. OnNetworkSpawn에서 NetworkVariable로 옮긴다.
    private byte pendingTeam;
    private bool pendingIsAI;

    private PlayerInput playerInput;
    private SimpleAIController aiController;
    private CharacterMotor motor;
    private PlayerBallHandler ballHandler;
    private CombatController combat;
    private DefenseController defense;
    private NetworkCombatReceiver combatReceiver;

    /// <summary>다른 플레이어에게서 온 전투 메시지를 이 선수에게 적용한다. 전투 컴포넌트가 없으면 null.</summary>
    public NetworkCombatReceiver CombatReceiver =>
        combatReceiver ??= combat != null ? new NetworkCombatReceiver(this, combat) : null;
    private CharacterState characterState;
    private CharacterAppearanceView appearanceView;
    private MaterialPropertyBlock propertyBlock;

    /// <summary>기절 여부는 서버가 정해 모두에게 복제한다.</summary>
    private readonly NetworkVariable<bool> stunned = new NetworkVariable<bool>(false);

    /// <summary>이 선수의 팀 (0 = Blue, 1 = Red).</summary>
    public byte Team => team.Value;

    /// <summary>AI가 조종하는 선수인지.</summary>
    public bool IsAIControlled => controlledByAI.Value;

    /// <summary>이 클라이언트가 직접 조종하는 선수인지(= 카메라가 따라가야 할 대상).</summary>
    public bool IsLocalHumanPlayer => IsOwner && !controlledByAI.Value;

    private void Awake()
    {
        playerInput = GetComponent<PlayerInput>();
        aiController = GetComponent<SimpleAIController>();
        motor = GetComponent<CharacterMotor>();
        ballHandler = GetComponent<PlayerBallHandler>();
        combat = GetComponent<CombatController>();
        characterState = GetComponent<CharacterState>();
        appearanceView = GetComponentInChildren<CharacterAppearanceView>();
        if (GetComponent<DirectP2pMovementSync>() == null)
            gameObject.AddComponent<DirectP2pMovementSync>();
        if (GetComponent<P2pPresentationDispatcher>() == null)
            gameObject.AddComponent<P2pPresentationDispatcher>();
        if (GetComponent<DirectP2pCombatSync>() == null)
            gameObject.AddComponent<DirectP2pCombatSync>();

        // 정체가 정해지기 전에 잘못 움직이지 않도록 둘 다 꺼두고 시작한다.
        if (playerInput != null) playerInput.enabled = false;
        if (aiController != null) aiController.enabled = false;
    }

    /// <summary>서버가 Spawn() 직전에 호출해 이 선수의 정체를 정한다.</summary>
    public void ServerPrepare(byte teamIndex, bool isAI)
    {
        pendingTeam = teamIndex;
        pendingIsAI = isAI;
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            team.Value = pendingTeam;
            controlledByAI.Value = pendingIsAI;
        }

        team.OnValueChanged += HandleTeamChanged;
        controlledByAI.OnValueChanged += HandleControlModeChanged;
        stunned.OnValueChanged += HandleStunChanged;

        // 전투 동작의 판정 경로(호스트 / 게스트→호스트 / 직접 P2P)는 네트워크 권한이 정한다.
        if (combat != null)
            combat.SetAuthority(new NetworkCombatAuthority(this, combat));
        if (characterState != null)
            characterState.SetNetwork(new NetworkCharacterStateLink(this));
        if (ballHandler != null)
            ballHandler.SetNetwork(new NetworkPlayerBallLink(this));
        // CombatController가 Awake에서 추가하므로 스폰 시점에 찾는다.
        defense = GetComponent<DefenseController>();
        if (defense != null)
            defense.DefenseChanged += HandleDefenseChanged;

        ApplyIdentity();
        RegisterWithMatch();
    }

    private void Update()
    {
        // 서버가 기절 상태 변화를 감지해 복제한다(피격뿐 아니라 시간이 지나 풀리는 것도 포함).
        if (!IsSpawned || !IsServer || characterState == null)
            return;

        if (stunned.Value != characterState.IsStunned)
            stunned.Value = characterState.IsStunned;
    }

    private void HandleStunChanged(bool previous, bool current)
    {
        if (IsServer || characterState == null) return; // 서버는 이미 실제 상태를 갖고 있다

        characterState.MirrorStun(current);
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer && ballHandler != null && ballHandler.HasBall)
            ballHandler.ForceRelease(Vector3.zero);

        team.OnValueChanged -= HandleTeamChanged;
        controlledByAI.OnValueChanged -= HandleControlModeChanged;
        stunned.OnValueChanged -= HandleStunChanged;

        if (combat != null)
            combat.SetAuthority(null);
        if (characterState != null)
            characterState.SetNetwork(null);
        if (ballHandler != null)
            ballHandler.SetNetwork(null);
        if (defense != null)
            defense.DefenseChanged -= HandleDefenseChanged;

        if (GameManager.Instance != null)
            GameManager.Instance.UnregisterCharacter(transform);
    }

    private void HandleTeamChanged(byte previous, byte current) => ApplyIdentity();
    private void HandleControlModeChanged(bool previous, bool current) => ApplyIdentity();

    /// <summary>복제된 팀/AI 값에 맞춰 컴포넌트 활성화와 팀 색을 다시 맞춘다.</summary>
    private void ApplyIdentity()
    {
        bool isAI = controlledByAI.Value;

        // 사람이 조종하는 선수의 입력은 그 사람의 클라이언트에서만 처리한다.
        if (playerInput != null)
            playerInput.enabled = IsOwner && !isAI;

        // AI 판단은 서버 한 곳에서만. 클라는 결과(트랜스폼/상태)만 받는다.
        if (aiController != null)
        {
            aiController.enabled = IsServer && isAI;
            if (IsServer && isAI && MatchSpawnPoints.Instance != null)
            {
                aiController.ConfigureGoals(
                    MatchSpawnPoints.Instance.GetAttackGoal(team.Value),
                    MatchSpawnPoints.Instance.GetOwnGoal(team.Value));
            }
        }

        // 이동은 소유자가 시뮬레이션하고 나머지는 트랜스폼을 복제받는다.
        // 비소유 인스턴스에서 모터가 Rigidbody를 건드리면 복제된 위치와 싸우게 된다.
        if (motor != null)
            motor.enabled = IsOwner;

        ApplyTeamColor();
        BindLocalPresentation();
    }

    private void ApplyTeamColor()
    {
        // 외형을 꾸밀 수 있는 모델은 피부와 머리색을 지키기 위해 유니폼만 팀 색으로 바꾼다.
        if (appearanceView != null)
        {
            appearanceView.SetTeamKit(team.Value == MatchSpawnPoints.TeamBlue);
            return;
        }

        Renderer[] renderers = (teamRenderers != null && teamRenderers.Length > 0)
            ? teamRenderers
            : GetComponentsInChildren<Renderer>(includeInactive: true);
        if (renderers == null || renderers.Length == 0) return;

        propertyBlock ??= new MaterialPropertyBlock();
        Color color = team.Value == MatchSpawnPoints.TeamBlue ? blueTeamColor : redTeamColor;

        foreach (Renderer renderer in renderers)
        {
            if (renderer == null) continue;
            renderer.GetPropertyBlock(propertyBlock);
            // URP Lit은 _BaseColor, 구형 셰이더 호환을 위해 _Color도 같이 넣는다.
            propertyBlock.SetColor("_BaseColor", color);
            propertyBlock.SetColor("_Color", color);
            renderer.SetPropertyBlock(propertyBlock);
        }
    }

    /// <summary>
    /// 내가 조종하는 선수라면 카메라와 HUD가 나를 보게 한다.
    /// 씬에 미리 놓인 카메라/HUD는 오프라인 캐릭터를 가리키고 있으므로 여기서 갈아끼운다.
    /// </summary>
    private void BindLocalPresentation()
    {
        if (!IsLocalHumanPlayer) return;

        if (Camera.main != null)
        {
            ThirdPersonActionCamera actionCamera = Camera.main.GetComponent<ThirdPersonActionCamera>();
            if (actionCamera != null)
            {
                Transform ball = BallController.ActiveBall != null ? BallController.ActiveBall.transform : null;
                actionCamera.SetTargets(transform, GetComponent<Rigidbody>(), ball);
            }

            // 시점 전환(레거시 카메라)도 같은 선수를 보게 맞춘다.
            CameraViewSwitcher viewSwitcher = Camera.main.GetComponent<CameraViewSwitcher>();
            if (viewSwitcher != null)
                viewSwitcher.SetTarget(transform);
        }

        AbilityCooldownUI cooldownUI = FindAnyObjectByType<AbilityCooldownUI>();
        if (cooldownUI != null)
            cooldownUI.SetTarget(GetComponent<CombatController>());

        ChargeGaugeUI chargeUI = FindAnyObjectByType<ChargeGaugeUI>();
        if (chargeUI != null)
            chargeUI.SetTarget(GetComponent<PlayerBallHandler>());
    }

    /// <summary>리셋(킥오프/득점 후) 대상으로 경기 매니저에 등록한다.</summary>
    private void RegisterWithMatch()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.RegisterCharacter(transform, transform.position, transform.rotation);
    }

    // ---------------- 공 동작 요청/연출 ----------------

    /// <summary>
    /// 내가 조종하는 선수의 공 동작을 서버에 요청한다.
    /// 공을 실제로 움직이는 것은 서버뿐이므로, 클라이언트는 "무엇을 하려는지"만 보낸다.
    /// </summary>
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    public void RequestBallActionRpc(BallActionKind kind, Vector3 direction, uint possessionRevision)
    {
        if (IsServer && IsSpawned && !IsAIControlled && IsFinite(direction))
            ballHandler?.ExecuteRequestedAction(kind, direction, possessionRevision);
    }

    /// <param name="stuns">방어자가 실제로 기절했는지. 기절 보호 중이면 false라서 호스트 복제본도 기절시키지 않는다.</param>
    public void ReportConfirmedHit(ulong attackerClientId, CombatActionKind kind, Vector3 attackerOrigin, uint possessionRevision, bool stuns)
    {
        if (IsSpawned && IsLocalHumanPlayer)
            ReportConfirmedHitRpc(attackerClientId, kind, attackerOrigin, possessionRevision, stuns);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void ReportConfirmedHitRpc(ulong attackerClientId, CombatActionKind kind, Vector3 attackerOrigin, uint possessionRevision, bool stuns)
    {
        if (!IsServer || !IsSpawned || !GameManager.PlayActive || IsAIControlled || attackerClientId == OwnerClientId || !IsFinite(attackerOrigin)
            || !NetworkManager.ConnectedClients.TryGetValue(attackerClientId, out NetworkClient attacker)
            || attacker.PlayerObject == null || !attacker.PlayerObject.TryGetComponent(out NetworkPlayerAgent attackerAgent)
            || attackerAgent.CombatReceiver == null
            || !attackerAgent.CombatReceiver.IsPlausibleContact(kind, attackerOrigin, transform.position))
        {
            return;
        }

        if (!IsOwner && stuns)
            CombatReceiver?.MirrorConfirmedHitStun(kind);
        if (possessionRevision != 0)
            CombatReceiver?.ApplyConfirmedBallHit(kind, attackerOrigin, possessionRevision);
    }

    public void BroadcastKickPresentation(Vector3 direction, bool shot)
    {
        if (IsServer && IsSpawned)
            KickPresentationRpc(direction, shot);
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
    private void KickPresentationRpc(Vector3 direction, bool shot) =>
        ballHandler?.PlayCommittedKickLocal(direction, shot, playAnimation: IsServer || !IsOwner);

    private static bool IsFinite(Vector3 value) =>
        float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);

    // ---------------- 전투 요청/결과 ----------------

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    public void RequestAiContactRpc(ulong targetId, CombatActionKind kind, Vector3 direction)
    {
        if (!IsServer || !IsSpawned || IsAIControlled || !IsFinite(direction)
            || kind != CombatActionKind.Punch && kind != CombatActionKind.SlideTackle && kind != CombatActionKind.CrossPunch
            || !NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(targetId, out NetworkObject target)
            || !target.TryGetComponent(out NetworkPlayerAgent targetAgent) || !targetAgent.IsAIControlled)
        {
            return;
        }

        CombatReceiver?.ResolveAiContact(targetAgent.characterState, kind, direction);
    }

    public void ServerAwardHitPower(PowerGaugeGainSource source)
    {
        if (IsServer && IsSpawned)
            AwardHitPowerRpc(source);
    }

    [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
    private void AwardHitPowerRpc(PowerGaugeGainSource source) => GetComponent<PowerGauge>()?.TryAdd(source);

    /// <summary>내가 조종하는 선수의 전투 동작을 서버에 요청한다. 맞았는지는 서버가 판정한다.</summary>
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    public void RequestCombatActionRpc(CombatActionKind kind, Vector3 direction)
    {
        if (!IsServer || !IsSpawned || IsAIControlled || !GameManager.PlayActive || combat == null || !IsFinite(direction)) return;

        switch (kind)
        {
            case CombatActionKind.Punch: combat.Punch(direction); break;
            case CombatActionKind.CrossPunch: combat.CrossPunch(direction); break;
            case CombatActionKind.SlideTackle: combat.SlideTackle(direction); break;
            case CombatActionKind.PowerStun: combat.TryPowerStun(direction); break;
        }
    }

    /// <summary>동작을 시작한 본인 말고 나머지에게 모션을 보여준다(본인은 이미 재생했다).</summary>
    public void BroadcastCombatAnimation(CombatActionKind kind)
    {
        if (!IsServer || !IsSpawned) return;

        CombatAnimationRpc(kind);
    }

    [Rpc(SendTo.NotOwner)]
    private void CombatAnimationRpc(CombatActionKind kind)
    {
        if (combat != null)
            combat.PlayActionPresentationLocal(kind);
    }

    /// <summary>서버가 피격 연출을 모든 클라이언트에서 재생시킨다.</summary>
    public void BroadcastHitPresentation(Vector3 hitPosition, Vector3 hitDirection, ulong victimObjectId)
    {
        if (!IsServer || !IsSpawned) return;

        HitPresentationRpc(hitPosition, hitDirection, victimObjectId);
    }

    [Rpc(SendTo.Everyone)]
    private void HitPresentationRpc(Vector3 hitPosition, Vector3 hitDirection, ulong victimObjectId)
    {
        if (combat == null) return;

        // 내가 때렸거나 내가 맞았을 때만 화면을 흔든다.
        bool involvesLocalPlayer = IsOwner || IsLocallyOwned(victimObjectId);
        combat.PlayHitPresentationLocal(hitPosition, hitDirection, involvesLocalPlayer);
    }

    private static bool IsLocallyOwned(ulong objectId)
    {
        if (objectId == 0 || NetworkManager.Singleton == null)
            return false;

        return NetworkManager.Singleton.SpawnManager.SpawnedObjects
                   .TryGetValue(objectId, out NetworkObject netObject)
               && netObject != null
               && netObject.IsOwner;
    }

    /// <summary>서버가 판정한 넉백을, 이동 권한을 가진 소유자에게 적용시킨다.</summary>
    public void ServerApplyKnockback(Vector3 impulse)
    {
        if (!IsServer || !IsSpawned) return;

        KnockbackRpc(impulse);
    }

    [Rpc(SendTo.Owner)]
    private void KnockbackRpc(Vector3 impulse)
    {
        if (characterState != null)
            characterState.ApplyKnockbackImpulse(impulse);
    }

    /// <summary>회피 무적을 서버에도 알린다. 서버가 모르면 무적이 판정에서 무시된다.</summary>
    [Rpc(SendTo.Server)]
    public void ReportInvulnerabilityRpc(float duration)
    {
        if (characterState != null)
            characterState.ApplyInvulnerability(duration);
    }

    // ---------------- 방어 ----------------

    /// <summary>AI의 공격은 호스트가 판정하므로, 게스트의 방어를 호스트 복제본에도 알린다.</summary>
    private void HandleDefenseChanged(bool active)
    {
        if (IsSpawned && IsOwner && !IsServer)
            ReportDefenseRpc(active);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void ReportDefenseRpc(bool active) => defense?.MirrorDefense(active);

    /// <summary>호스트가 판정한 막기를 나머지 화면에 보여준다. 막은 선수의 소유자는 방어 소모와 보상도 적용한다.</summary>
    public void BroadcastBlock(Vector3 attackerPosition)
    {
        if (IsServer && IsSpawned)
            BlockPresentationRpc(attackerPosition);
    }

    [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
    private void BlockPresentationRpc(Vector3 attackerPosition)
    {
        if (defense == null)
            return;
        if (IsOwner)
            defense.ApplyConfirmedBlock(attackerPosition);
        else
            defense.PlayBlockPresentation(attackerPosition);
    }

    // ---------------- 리셋(순간이동) ----------------

    /// <summary>
    /// 이 선수를 지정 위치로 되돌린다. 서버가 호출한다.
    ///
    /// 이동은 소유자 권한이라 서버가 남의 캐릭터를 직접 옮겨봐야 곧 덮어써진다.
    /// 그래서 실제 이동은 소유자에게 시켜야 한다.
    /// </summary>
    /// <summary>
    /// 킥오프 리셋을 소유자에게 지시한다. 이동·스태미나·쿨다운처럼 소유자 쪽에서 도는 상태는
    /// 소유자가 직접 리셋해야 하므로, 위치 이동과 함께 같은 경기 리셋을 소유자 쪽에서도 실행한다.
    /// </summary>
    public void ServerRequestKickoffReset(Vector3 position, Quaternion rotation)
    {
        if (!IsServer || !IsSpawned) return;

        KickoffResetRpc(position, rotation);
    }

    bool IKickoffResetRelay.TryRequestKickoffReset(Vector3 position, Quaternion rotation)
    {
        // 스폰 전에는 이동 권한이 이 프로세스에 있으므로 GameManager가 직접 옮긴다.
        // 서버가 아니면 아무것도 보내지 않는다. 리셋은 서버의 리셋 흐름이 소유자에게 지시한다.
        if (!IsSpawned)
            return false;

        ServerRequestKickoffReset(position, rotation);
        return true;
    }

    [Rpc(SendTo.Owner)]
    private void KickoffResetRpc(Vector3 position, Quaternion rotation)
    {
        MatchReset.Apply(gameObject, MatchResetScope.Kickoff);
        Rigidbody body = GetComponent<Rigidbody>();
        if (body != null && !body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        // 보간 때문에 이전 위치에서 미끄러지듯 오는 것을 막고 즉시 옮긴다.
        NetworkTransform networkTransform = GetComponent<NetworkTransform>();
        if (networkTransform != null)
            networkTransform.Teleport(position, rotation, transform.localScale);
        else
            transform.SetPositionAndRotation(position, rotation);

        // Transform만 옮기면 Rigidbody 보간이 이전 위치로 되돌릴 수 있으므로 물리 위치도 함께 옮긴다.
        if (body != null)
        {
            body.position = position;
            body.rotation = rotation;
        }
    }
}
