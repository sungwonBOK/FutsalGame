using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 경기 전체 흐름(게임 루프)을 총괄한다.
/// 상태: Kickoff(카운트다운) → Playing(진행) → GameOver(종료). Pause 액션으로 일시정지/재개.
/// 점수·타이머·승패를 관리하고, 각 상태에 맞춰 PlayActive로 입력·AI·공 소유를 잠그거나 푼다.
///
/// 표현(UI)은 이 매니저가 직접 그리지 않는다 — MatchUI가 아래 공개 상태
/// (State/PlayerScore/OpponentScore/TimeRemaining/CenterMessage/IsPaused)를 읽어 담당한다.
/// 즉 "로직=GameManager, 표시=MatchUI"로 분리한다.
///
/// 기존 플레이 로직(이동/슛/전투/득점 판정)은 변경하지 않는다.
/// 모든 플레이어/AI/공은 GameManager.PlayActive만 확인하므로, 상태 전환만으로 락이 걸린다.
/// </summary>
public class GameManager : MonoBehaviour
{
    public enum MatchState { Kickoff, Playing, GameOver }

    public static GameManager Instance { get; private set; }

    /// <summary>플레이 활성 상태. Playing이면서 일시정지가 아닐 때만 true → 입력/AI/공 소유가 동작한다.</summary>
    public static bool PlayActive { get; private set; }

    [Header("Scene References")]
    [Tooltip("공 Rigidbody. 비우면 이름 'Ball'로 자동 검색.")]
    [SerializeField] private Rigidbody ball;
    [SerializeField] private Transform player;
    [SerializeField] private Transform opponent;
    [SerializeField] private GameplayInputReader inputReader;

    [Header("Match Rules")]
    [Tooltip("경기 제한 시간(초). 기본 180초 = 3분. Playing 중에만 흐른다.")]
    [SerializeField] private float matchDuration = 180f;
    [Tooltip("이 점수에 먼저 도달하면 시간과 무관하게 즉시 경기 종료. 0 이하면 비활성(시간 제한만 사용).")]
    [SerializeField] private int targetScore = 0;

    [Header("Kickoff / Timing")]
    [Tooltip("킥오프 카운트다운 시작 숫자 (3 → \"3, 2, 1, START!\").")]
    [SerializeField] private int countdownFrom = 3;
    [Tooltip("카운트다운 숫자 하나당 표시 시간(초).")]
    [SerializeField] private float countdownStep = 1f;
    [Tooltip("\"START!\" 표시 시간(초).")]
    [SerializeField] private float startFlashDuration = 0.6f;
    [Tooltip("득점 시 \"GOAL!\"을 표시하는 시간(초). 이후 킥오프 카운트다운으로 이어진다.")]
    [SerializeField] private float goalFlashDuration = 1.4f;
    [Tooltip("득점 후 공이 네트로 날아가 펄럭이도록 공 리셋을 지연하는 시간(초). 캐릭터는 즉시 리셋.")]
    [SerializeField] private float netCelebrationDelay = 0.7f;

    [Header("Ball Safety Net")]
    [SerializeField] private float ballMinHeight = -3f;
    [SerializeField] private float ballMaxHeight = 25f;

    [Header("Effects")]
    [Tooltip("득점 축하 파티클 프리팹 (득점 팀 색으로 tint).")]
    [SerializeField] private GameObject goalEffectPrefab;

    [Header("Flow")]
    [Tooltip("Play 시 자동으로 경기를 시작할지. 메뉴/로비에서 시작을 제어하려면 끈다(메뉴가 BeginMatch 호출).")]
    [SerializeField] private bool autoStartMatch = true;

    // --- 공개 상태 (MatchUI가 읽는다) ---
    public MatchState State { get; private set; }
    public bool IsPaused { get; private set; }
    public int PlayerScore { get; private set; }
    public int OpponentScore { get; private set; }
    public float TimeRemaining { get; private set; }
    /// <summary>화면 중앙에 크게 표시할 메시지(카운트다운/GOAL!/결과). 빈 문자열이면 표시하지 않는다.</summary>
    public string CenterMessage { get; private set; } = "";

    // 시작 상태 저장 (리셋용)
    private Vector3 ballStart;
    private Collider ballCollider;
    private BallController ballController;
    private IMatchNetwork network;

    /// <summary>리셋 대상 캐릭터와 그 시작 위치. 오프라인은 씬 배치분, 온라인은 스폰된 선수들이 등록된다.</summary>
    private readonly struct RegisteredCharacter
    {
        public readonly Transform Target;
        public readonly Vector3 StartPosition;
        public readonly Quaternion StartRotation;

        public RegisteredCharacter(Transform target, Vector3 startPosition, Quaternion startRotation)
        {
            Target = target;
            StartPosition = startPosition;
            StartRotation = startRotation;
        }
    }

    private readonly List<RegisteredCharacter> registeredCharacters = new List<RegisteredCharacter>();

    private ThirdPersonActionCamera actionCamera;
    private bool scoringLocked; // 한 골에 대한 중복 처리 방지
    private bool matchHasBegun;

    private void Awake()
    {
        Instance = this;
        State = MatchState.Kickoff;
        IsPaused = false;
        Time.timeScale = 1f;
        RefreshPlayActive();

        if (ball == null)
        {
            GameObject b = GameObject.Find("Ball");
            if (b != null) ball = b.GetComponent<Rigidbody>();
        }
        if (ball != null)
        {
            ballCollider = ball.GetComponent<Collider>();
            ballController = ball.GetComponent<BallController>();
        }
        if (Camera.main != null) actionCamera = Camera.main.GetComponent<ThirdPersonActionCamera>();
    }

    private void Start()
    {
        // 시작 위치/회전 저장 (리셋에 사용).
        if (ball != null) ballStart = ball.position;

        // 씬에 미리 배치된 캐릭터를 리셋 대상으로 등록한다(오프라인 경기 경로).
        RegisterCharacter(player);
        RegisterCharacter(opponent);

        if (autoStartMatch)
            StartCoroutine(NewMatchRoutine());
    }

    /// <summary>
    /// 이 프로세스가 경기 흐름을 굴려도 되는지. 오프라인이면 항상 true.
    /// 온라인에서는 한 곳에서만 굴리고, 나머지는 복제받은 상태를 반영하기만 한다(ApplyReplicatedState).
    /// </summary>
    public bool HasMatchAuthority
    {
        get
        {
            if (network == null)
                return true;
            try
            {
                return network.HasAuthority;
            }
            catch (Exception error)
            {
                // 판단할 수 없으면 경기 상태를 바꾸지 않는다(두 곳에서 점수를 세는 것보다 안전하다).
                Debug.LogException(error, this);
                return false;
            }
        }
    }

    private bool IsOnline
    {
        get
        {
            if (network == null)
                return false;
            try
            {
                return network.IsOnline;
            }
            catch (Exception error)
            {
                // 온라인일 수도 있으면 타임스케일을 멈추지 않는다(남들은 계속 움직인다).
                Debug.LogException(error, this);
                return true;
            }
        }
    }

    private bool BallHasAuthority => ballController == null || ballController.HasAuthority;

    /// <summary>온라인 경기 흐름을 주입한다. null이면 오프라인으로 돌아간다.</summary>
    public void SetNetwork(IMatchNetwork value) => network = value;

    /// <summary>주입한 쪽이 떠날 때, 아직 자기가 주입된 경우에만 오프라인으로 되돌린다.</summary>
    public void ClearNetwork(IMatchNetwork expected)
    {
        if (network == expected)
            network = null;
    }

    /// <summary>메뉴/로비에서 경기를 시작시킬 때 호출. (autoStartMatch를 끈 경우)</summary>
    public void BeginMatch()
    {
        if (!HasMatchAuthority)
            return;

        StopAllCoroutines();
        StartCoroutine(NewMatchRoutine());
    }

    private void Update()
    {
        // 경기 진행(시간·일시정지·재시작)은 흐름을 굴리는 쪽에서만 판단한다.
        if (!matchHasBegun || !HasMatchAuthority)
            return;

        // Pause: 일시정지/재개 토글 (종료 화면에서는 무시).
        if (inputReader != null &&
            inputReader.ReadButton(GameplayInputAction.Pause).WasPressed &&
            State != MatchState.GameOver)
            TogglePause();

        // 경기 시간은 Playing 중에만 흐른다. (일시정지 시 timeScale=0이라 deltaTime=0이지만 상태로도 이중 차단.)
        if (State == MatchState.Playing && !IsPaused)
        {
            EnforceBallHeightLimits();
            TimeRemaining -= Time.deltaTime;
            if (TimeRemaining <= 0f)
            {
                TimeRemaining = 0f;
                EndMatch();
            }
        }
    }

    /// <summary>
    /// 일시정지/재개 토글.
    /// 오프라인에서는 Time.timeScale로 전부 멈추지만, 온라인에서는 타임스케일을 건드리지 않는다.
    /// 내 쪽 시간만 멈춰봐야 남들은 계속 움직이고, 네트워크 보간까지 흔들리기 때문이다.
    /// 대신 복제되는 일시정지 상태가 PlayActive를 통해 모두의 조작을 잠근다.
    /// </summary>
    private void TogglePause()
    {
        IsPaused = !IsPaused;

        if (!IsOnline)
            Time.timeScale = IsPaused ? 0f : 1f;

        RefreshPlayActive();
    }

    /// <summary>현재 상태/일시정지 여부로 PlayActive를 갱신한다.</summary>
    private void RefreshPlayActive()
    {
        PlayActive = (State == MatchState.Playing) && !IsPaused;
    }

    /// <summary>
    /// 서버가 복제해준 경기 상태를 그대로 반영한다(클라이언트 전용).
    /// 점수·시간·중앙 메시지는 MatchUI가 읽어 그리고, PlayActive는 조작 잠금에 쓰인다.
    /// </summary>
    public void ApplyReplicatedState(
        MatchState replicatedState,
        int replicatedPlayerScore,
        int replicatedOpponentScore,
        float replicatedTimeRemaining,
        bool replicatedPaused,
        string replicatedCenterMessage)
    {
        State = replicatedState;
        PlayerScore = replicatedPlayerScore;
        OpponentScore = replicatedOpponentScore;
        TimeRemaining = replicatedTimeRemaining;
        IsPaused = replicatedPaused;
        CenterMessage = replicatedCenterMessage ?? "";

        RefreshPlayActive();
    }

    // --- 경기 흐름 ---

    /// <summary>0:0, 시간 리셋, 위치 리셋 후 킥오프부터 새 경기 시작. (최초 시작/재시작 공용)</summary>
    private IEnumerator NewMatchRoutine()
    {
        matchHasBegun = true;
        // 재시작이 일시정지 화면에서 눌릴 수 있으니 확실히 복구.
        IsPaused = false;
        Time.timeScale = 1f;

        PlayerScore = 0;
        OpponentScore = 0;
        TimeRemaining = matchDuration;
        scoringLocked = false;
        ResetRegisteredCharacters(MatchResetScope.NewMatch);

        yield return StartCoroutine(KickoffRoutine());
    }

    /// <summary>"3, 2, 1, START!" 카운트다운. 카운트 동안 PlayActive=false로 모두 정지.</summary>
    private IEnumerator KickoffRoutine()
    {
        State = MatchState.Kickoff;
        RefreshPlayActive();

        ResetCharacters();
        ResetBall();

        for (int n = countdownFrom; n >= 1; n--)
        {
            CenterMessage = n.ToString();
            yield return new WaitForSeconds(countdownStep);
        }
        CenterMessage = "START!";
        yield return new WaitForSeconds(startFlashDuration);

        CenterMessage = "";
        scoringLocked = false;
        State = MatchState.Playing;
        RefreshPlayActive();
    }

    /// <summary>골 트리거가 호출한다. playerScored=true면 플레이어 득점, false면 상대(AI) 득점.</summary>
    public void GoalScored(bool playerScored, Vector3 goalPos)
    {
        if (!HasMatchAuthority) return; // 복제받는 쪽이 따로 세면 같은 골이 여러 번 들어간다
        if (State != MatchState.Playing || IsPaused || scoringLocked) return;
        scoringLocked = true;

        if (playerScored) PlayerScore++;
        else OpponentScore++;

        // 득점 연출은 한 번만 터지는 것이라 상태 복제로는 전달되지 않는다. 서버가 따로 알린다.
        if (!TryBroadcastGoal(goalPos, playerScored))
            PlayGoalPresentationLocal(goalPos, playerScored);

        bool matchPoint = targetScore > 0 && (PlayerScore >= targetScore || OpponentScore >= targetScore);
        StartCoroutine(GoalRoutine(matchPoint));
    }

    private bool TryBroadcastGoal(Vector3 goalPos, bool playerScored)
    {
        if (network == null)
            return false;
        try
        {
            return network.TryBroadcastGoal(goalPos, playerScored);
        }
        catch (Exception error)
        {
            // 득점은 이미 셌다. 방송이 실패해도 이 화면에서는 연출하고 킥오프로 넘어간다.
            Debug.LogException(error, this);
            return false;
        }
    }

    /// <summary>득점 연출(축하 파티클·환호·카메라 흔들림)을 이 클라이언트에서만 재생한다.</summary>
    public void PlayGoalPresentationLocal(Vector3 goalPos, bool playerScored)
    {
        if (goalEffectPrefab != null)
        {
            GameObject fx = Instantiate(goalEffectPrefab, goalPos + Vector3.up * 1f, Quaternion.identity);
            Color c = playerScored ? new Color(1f, 0.85f, 0.2f) : new Color(0.7f, 0.3f, 0.9f);
            foreach (ParticleSystem ps in fx.GetComponentsInChildren<ParticleSystem>())
            {
                ParticleSystem.MainModule m = ps.main;
                m.startColor = c;
            }
        }
        if (AudioManager.Instance != null) AudioManager.Instance.PlayGoal();
        if (actionCamera != null) actionCamera.AddShake(0.35f);
    }

    /// <summary>"GOAL!" 표시 → (네트 연출) → 킥오프 카운트다운 또는 경기 종료.</summary>
    private IEnumerator GoalRoutine(bool endMatchAfter)
    {
        State = MatchState.Kickoff; // 득점 연출/리셋 동안 플레이 잠금
        RefreshPlayActive();

        CenterMessage = "GOAL!";
        ResetCharacters();                                    // 캐릭터는 즉시 시작 위치로
        yield return new WaitForSeconds(netCelebrationDelay); // 공이 네트로 날아가 펄럭이는 시간
        ResetBall();                                          // 그 다음 공을 중앙으로

        float remain = goalFlashDuration - netCelebrationDelay;
        if (remain > 0f) yield return new WaitForSeconds(remain);

        if (endMatchAfter)
            EndMatch();
        else
            yield return StartCoroutine(KickoffRoutine());
    }

    /// <summary>경기 종료: 점수를 비교해 승/패/무를 표시하고 재시작 입력을 기다린다.</summary>
    private void EndMatch()
    {
        State = MatchState.GameOver;
        IsPaused = false;
        Time.timeScale = 1f;
        RefreshPlayActive();

        ResetCharacters();
        ResetBall();

        string result;
        if (PlayerScore > OpponentScore) result = "PLAYER WINS!";
        else if (OpponentScore > PlayerScore) result = "AI WINS!";
        else result = "DRAW";

        CenterMessage = result + "\n(R: 재시작)";
    }

    // --- 리셋 유틸 (기존 로직 유지) ---

    /// <summary>공을 소유 해제하고 중앙으로 되돌린다(속도 0).</summary>
    private void ResetBall()
    {
        if (!BallHasAuthority)
            return;

        if (ballController != null)
        {
            ballController.ResetTo(ballStart, ball.rotation);
            return;
        }

        PlayerBallHandler.ClearPossession();
        if (ball != null)
        {
            if (ballCollider != null) ballCollider.enabled = true;
            ball.isKinematic = false;
            ball.linearVelocity = Vector3.zero;
            ball.angularVelocity = Vector3.zero;
            ball.position = ballStart;
            ball.transform.position = ballStart;
        }
    }

    private void EnforceBallHeightLimits()
    {
        if (!BallHasAuthority)
            return;

        if (ball == null || PlayerBallHandler.CurrentOwner != null)
            return;

        // 수평 경계는 코트 벽이 처리하고, 높이 제한을 벗어난 공만 복구한다.
        float height = ball.position.y;
        if (height < ballMinHeight || height > ballMaxHeight)
            ResetBall();
    }

    /// <summary>등록된 모든 캐릭터를 시작 위치로 되돌린다.</summary>
    private void ResetCharacters()
    {
        for (int i = registeredCharacters.Count - 1; i >= 0; i--)
        {
            RegisteredCharacter entry = registeredCharacters[i];
            if (entry.Target == null)
            {
                registeredCharacters.RemoveAt(i); // 파괴된(디스폰된) 선수 정리
                continue;
            }
            ResetCharacter(entry.Target, entry.StartPosition, entry.StartRotation);
        }
    }

    /// <summary>현재 위치를 시작 위치로 삼아 리셋 대상에 등록한다(씬 배치 캐릭터용).</summary>
    private void RegisterCharacter(Transform target)
    {
        if (target != null)
            RegisterCharacter(target, target.position, target.rotation);
    }

    /// <summary>
    /// 리셋(킥오프/득점 후) 대상으로 캐릭터를 등록한다.
    /// 네트워크로 스폰된 선수가 자신의 스폰 위치와 함께 호출한다.
    /// </summary>
    public void RegisterCharacter(Transform target, Vector3 startPosition, Quaternion startRotation)
    {
        if (target == null) return;

        for (int i = 0; i < registeredCharacters.Count; i++)
            if (registeredCharacters[i].Target == target) return; // 중복 등록 방지

        registeredCharacters.Add(new RegisteredCharacter(target, startPosition, startRotation));
    }

    /// <summary>디스폰/파괴된 캐릭터를 리셋 대상에서 제거한다.</summary>
    public void UnregisterCharacter(Transform target)
    {
        if (target == null) return;

        for (int i = registeredCharacters.Count - 1; i >= 0; i--)
            if (registeredCharacters[i].Target == target)
                registeredCharacters.RemoveAt(i);
    }

    private void ResetCharacter(Transform t, Vector3 pos, Quaternion rot)
    {
        if (t == null) return;

        // 네트워크 선수는 이동 권한이 소유자에게 있으므로 여기서 직접 옮기면 곧 덮어써진다.
        // 소유자에게 이동을 지시하고, 소유자 쪽 상태(스태미나, 쿨다운 등)도 소유자가 같은 리셋을 실행한다.
        if (!TryRelayKickoffReset(t, pos, rot))
            ApplyTransformReset(t, pos, rot);

        MatchReset.Apply(t.gameObject, MatchResetScope.Kickoff);
    }

    private bool TryRelayKickoffReset(Transform t, Vector3 pos, Quaternion rot)
    {
        if (!t.TryGetComponent(out IKickoffResetRelay relay))
            return false;
        try
        {
            return relay.TryRequestKickoffReset(pos, rot);
        }
        catch (Exception error)
        {
            // 지시가 실패하면 적어도 이 화면에서는 시작 위치로 되돌린다.
            Debug.LogException(error, t);
            return false;
        }
    }

    private void ApplyTransformReset(Transform t, Vector3 pos, Quaternion rot)
    {
        Rigidbody rb = t.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        t.position = pos;
        t.rotation = rot;
    }

    /// <summary>등록된 모든 선수에게 리셋을 적용한다(위치는 건드리지 않는다).</summary>
    private void ResetRegisteredCharacters(MatchResetScope scope)
    {
        for (int i = registeredCharacters.Count - 1; i >= 0; i--)
        {
            Transform target = registeredCharacters[i].Target;
            if (target == null)
            {
                registeredCharacters.RemoveAt(i); // 파괴된(디스폰된) 선수 정리
                continue;
            }
            MatchReset.Apply(target.gameObject, scope);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        PlayActive = true;   // 안전 복구
        Time.timeScale = 1f; // 일시정지 중 파괴돼도 타임스케일 복구
    }
}
