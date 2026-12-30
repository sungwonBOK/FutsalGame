# Futsal Brawl 구현 상태

업데이트: 2026-07-18
기준 브랜치: `develop_merge`

현재 체크아웃 기준의 구현 상태만 기록한다. 세부 설계나 작업 이력은 이 문서에 길게 누적하지 않는다.

## 2026-12-30 타격 판정과 모션 맞추기

규칙

- 주먹·발이 닿는 시각은 `CombatConfig`의 `contactTime` 한 곳에서 정한다. 오프라인·AI·방장 판정·직접 P2P가 `GetContactTime`으로 같은 값을 쓴다. 효과뿐 아니라 기절·넉백·공 놓침도 그 순간에 적용된다.
- 펀치 모션은 `contactTime`에 맞춰 빨라지거나 느려진다(`GetMotionSpeed`). 원래 동작에서 주먹이 닿는 시각은 0.52초(`NaturalPunchContactTime`)이며, 애니메이션 클립을 바꾸면 다시 재야 한다. 태클의 0.10초는 측정값이고 모션 속도가 따라 바뀌지 않는다.
- 펀치가 닿을 수 있는 구간은 닿은 뒤 0.1초까지다. 그 전에 상대가 벗어나면 빗나가고, 공격자가 기절하거나 잡히거나 다른 동작을 시작하면 취소된다. 방향은 누른 순간이 아니라 닿는 순간에 몸이 향한 쪽이다. 태클 중에는 펀치를 시작할 수 없다.

수치 (`DefaultCombatConfig.asset`, 항목마다 커밋이 따로라 하나만 되돌릴 수 있다)

| 항목 | 이전 | 지금 | 커밋 |
|---|---|---|---|
| 펀치·크로스 펀치 사거리 `range`/`radius` | 1.3/0.7 (중심 간 약 2.5m) | 0.7/0.4 (약 1.6m) | `60d786f` |
| 펀치·크로스 펀치 `contactTime` | 0.52초 | 0.3초 | `9ab13f3` |
| 기절이 끝난 뒤 다시 기절하지 않는 시간 `StunProtectionTime` | 0초 | 0.7초 | `97066d5` |

- 기절 중이거나 보호 중에 맞아도 효과와 넉백은 나온다. 파워 스턴의 거리는 `PowerStunRange`/`PowerStunRadius`로 분리해 그대로 두었다.

고친 문제

- 기본 펀치가 왼쪽 옆으로 뻗던 것을 정면으로 고쳤다(클립 가져오기 설정).
- 막기와 공격의 번호가 겹쳐, 막은 뒤 첫 공격이나 막기 모션이 상대 화면에 나오지 않던 문제.
- 온라인에서 게스트가 AI의 공격을 막아도 맞던 문제.
- 다른 동작에서 이어질 때 공격 모션이 0.1~0.16초 늦게 시작하던 문제.
- 돌아서거나 태클하면 바라보지 않는 쪽으로 펀치가 맞던 문제, 겹쳐 누른 펀치가 둘 다 맞던 문제.
- 온라인 게스트 화면에서 AI가 방장 선수 쪽으로 튀던 문제. AI도 방장 소유라 방장의 이동 정보를 AI가 함께 받았다(`DirectP2pMovementSync`).

검증

- EditMode 479/479.
- 한 PC 2인 온라인 경기(직접 연결, AI 포함)를 양쪽 화면에서 측정: 사람끼리와 AI가 때릴 때 펀치 효과 0.30~0.33초, 태클 0.10~0.12초. 막기와 막은 뒤 첫 공격이 양쪽에 보였다. 0.6초마다 번갈아 때리면 1.0초 기절한 뒤 0.8초 넘게 움직일 수 있었다.
- 게스트가 AI를 때린 10번은 모두 맞았다. 방장의 확인을 기다리므로 게스트 화면에서는 효과가 약 0.1초 늦다(펀치 0.40~0.44초, 태클 0.20초).

확인하지 않은 것과 남은 점

- 서로 다른 PC, 방장 경유 연결은 확인하지 않았다. 지연이 크면 달리는 상대에게 맞는 거리가 화면보다 길어 보일 수 있다.
- 파워 스턴에는 전용 모션과 효과가 없다. 같은 팀도 때릴 수 있다. 싸움에 끼지 않은 다른 플레이어의 화면에는 타격 효과가 나오지 않는다.

## 2026-12-29 상대 움직임 지연 줄이기 (1단계)

- 이동 정보를 초당 20번에서 50번으로 늘리고 수평 속도를 함께 보낸다(`P2pSnapshotCodec`, 26바이트). 받는 쪽은 그 속도로 계속 움직이면서 받은 위치와의 차이를 줄인다(`P2pSnapshotPresentation`). 새 정보가 0.1초 넘게 없으면 예측을 멈춘다.
- 직접 연결마다 이동 전용 `movement-v1` 채널(순서 없음, 재전송 없음)을 추가했다. 전투는 `gameplay-v1`로 순서대로 빠짐없이 보낸다. 이동 채널이 열리지 않았으면 이동도 `gameplay-v1`로 보낸다.
- 방장을 거치는 이동 정보는 상대마다 초당 약 25번으로 줄인다(`RelayedMovementLimiter`).
- 피격 판정 규칙은 바꾸지 않았다. 방 검색 키는 `frontend-v6`이다.
- 근거는 간단한 계산 모형이다(초속 6m 달리기, 네트워크 34ms 가정): 네트워크 외 추가 지연이 약 110ms에서 약 10ms로 준다. 실제 게임에서 잰 값이 아니다.
- 확인: 순수 C# 테스트만 Unity 밖에서 통과했다. Unity 컴파일과 플레이는 아직 확인하지 않았다.

## 2026-12-29 직접 연결이 되는 경우 늘리기

- 직접 연결에 실패하거나 끊긴 쌍은 방장을 거쳐 주고받는 동안 2, 5, 10, 20, 40초 간격으로 최대 5번 다시 시도한다(`DirectP2p/P2pReconnectSchedule`). 열리면 그 쌍만 직접 연결로 돌아가고, 30초 이상 유지되면 횟수를 처음부터 센다. 클라이언트 번호가 작은 쪽만 다시 시작한다.
- `P2pSessionKey.Attempt`가 시도 번호다. 신호 메시지(`Futsal.DirectP2P.Signal.v2`)에 담아 이전 시도의 늦은 신호를 무시한다.
- 쓸 수 없는 주소 후보 하나 때문에 시도 전체를 끝내지 않는다. 일찍 온 신호를 보관하는 `P2pSignalInbox`는 자리가 모자라면 연결 제안·응답 대신 주소 후보부터 버린다.
- STUN은 Google과 Cloudflare 두 곳을 쓴다. 둘 다 계정이 필요 없다.
- 실패하면 `[P2P] ... candidates local(...) remote(...)` 로그에 주소 종류별 개수만 남긴다. `public=0`이면 공인 주소를 알아내지 못한 것이다.
- 양쪽 공유기가 모두 엄격하거나 UDP가 막힌 곳은 코드로 해결할 수 없어 계속 방장을 거친다.
- 확인: 순수 C# 테스트만 Unity 밖에서 통과했다. Unity 컴파일과 실제 연결은 아직 확인하지 않았다.

## 2026-12-28 직접 연결 실패 시 방장 경유

- 사람 사이의 이동·전투 데이터는 먼저 직접 WebRTC로 연결한다. 직접 연결에 실패한 쌍만 `GameplayTransport/NgoGameplayRelay`가 NGO 연결(온라인 방은 Unity Relay)로 전달하고, 게스트끼리면 방장이 그대로 넘긴다. 나머지 쌍의 직접 연결은 유지한다.
- `P2pMeshController`가 상대별 경로를 정한다. `IsMeshOpen`은 모든 상대와 직접 또는 방장 경유로 통신할 수 있다는 뜻이고, `HasFailedPeer`는 대신할 경로도 없는 상대가 있다는 뜻이다. 그래서 직접 연결이 막힌 방도 경기를 시작할 수 있다.
- 경기 중 직접 채널이 닫히거나, 경기 데이터가 3초 동안 오지 않거나, 상대가 먼저 방장 경유로 보내기 시작하면 그 쌍만 바꾼다. 바뀐 뒤에도 직접 연결을 다시 시도하고, 열리면 돌아온다(2026-12-29 항목).
- 방장 경유 데이터 중 이동 정보는 재전송하지 않고, 전투는 순서대로 빠짐없이 보낸다.
- 잡기는 실제 잡은 사람과 잡힌 사람에게만 적용한다. `GrabStarted`에 잡은 사람을 적어(전투 패킷 버전 3) 구경하는 화면도 같은 두 사람을 보여준다. 타격 결과 연출도 판정한 상대의 위치를 쓴다.
- 대기실에서 방장 경유 상대가 있으면 안내 문구를 보여준다. 방 검색 키는 `frontend-v6`이며 이전 빌드와 만나지 않는다.
- 직접 연결 실패는 닿지 않는 TURN 주소를 넣고 `FUTSAL_TURN_FORCE_RELAY=1`로 실행하면 재현할 수 있다.
- 온라인 방은 Relay에 UDP(DTLS)로 먼저 연결하고, 10초 안에 연결되지 않으면 그 플레이어만 WebSocket(WSS)으로 다시 시도한다. `RelayRoutePolicy`가 정하며, 게임을 끌 때까지 WSS가 통했던 사실을 기억한다. `FUTSAL_RELAY_PROTOCOL=wss`로 WSS를 강제할 수 있다. 방장이 다시 시도하면 방을 지우고 새로 만든다.
- UDP를 먼저 쓰는 이유: WSS에서는 방장 화면이 멈춘 뒤 Relay 연결이 닫히고 다시 연결되지 않아 참가자가 모두 끊겼다(3인 방장 경유, 큐 128은 1초 멈춤에서, 큐 4096은 5초 멈춤 3번 중 2번). 같은 5초 멈춤을 DTLS는 두 번 모두 견뎠다. WSS로 대신 연결한 플레이어에게는 이 위험이 남는다.
- 방장이 나가거나 방장과의 NGO 연결이 끊기면 경기가 끝나는 것은 그대로다.

## 2026-11-17 AI 경고·이름 정리와 큰 파일 나누기

- AI: `SimpleAIController`는 생성 직후가 아니라 공격 골대가 실제로 필요한 순간에도 없을 때만 한 번 경고한다. 온라인 AI가 스폰 직후 `ConfigureGoals`로 골대를 받기 전에 찍히던 잘못된 경고(경기마다 양쪽 7회)가 사라진다.
- 이름: 게임 폴더에 남은 전송 방식 이름을 바꿨다. `CharacterState.ApplySelfResolvedHit`(이전 `ApplyDirectP2pHit`), `GrabController.BeginResolvedGrab`(이전 `BeginP2pSession`).
- `CombatController`(602 → 475줄): 대상 찾기·조준 보정을 `Combat/CombatTargeting`으로 분리. 조준 보정이 동작마다 배열을 새로 만들던 `Physics.OverlapSphere`를 공용 NonAlloc 버퍼로 바꿨다. 펀치·크로스 펀치는 `PerformMelee` 하나로, 반복되던 행동 가능 검사는 `CanAct`로 합쳤다.
- `GameManager`(546 → 393줄): 선수 등록 목록·선수/공 시작 위치 리셋·킥오프 리셋 지시·공 높이 안전망을 `Match/KickoffResetter`로 분리. `GameManager`는 경기 흐름과 리셋 시점만 정한다.
- `PlayerBallHandler`(537 → 467줄): 네트워크 중계(보낸 스프린트 기억, 원격 스프린트 상태, 동작 종류 변환, 예외 처리된 네트워크 호출)를 `Ball/PlayerBallNetworkRelay`로 분리.
- 새 클래스는 모두 일반 C# 클래스라 프리팹·씬 변경이 없다. 동작 변화 없음(AI 경고 시점 제외).
- 검증: Unity Editor(Unity MCP) EditMode 전체 373/373 통과. 새 테스트는 `SimpleAIGoalWarningTests`, `CombatTargetingTests`, `KickoffResetterTests`, `PlayerBallNetworkRelayTests`. 빌드 수동 확인은 `BUILD_TEST.md`.

## 2026-11-17 경기 권한 경계

- `ExperimentalNet` 바깥의 런타임 코드는 이제 네트워크 타입을 하나도 참조하지 않는다. 온라인 권한은 모두 인터페이스 주입으로 받는다.
- `GameManager`의 경기 흐름 권한·온라인 여부·득점 연출 방송은 `Match/IMatchNetwork`로 주입된다(`HasMatchAuthority`, `SetNetwork`). `NetworkMatchState`가 스폰 때 넣고, 씬 로드 순서에 대비해 매 프레임 확인하며, 디스폰 때 자기가 넣은 경우만 뺀다.
- 선수 킥오프 리셋 지시는 `Match/IKickoffResetRelay`(`NetworkPlayerAgent`가 구현)를 거친다. 공 리셋은 `BallController.ResetTo`가 하고, 다른 화면의 순간이동은 `IBallNetwork.Teleport`로 보낸다.
- `GoalTrigger`는 `GameManager.HasMatchAuthority`와 공의 `BallController.HasAuthority`로 득점 판정 여부를 정한다. `GameManager.GoalScored`도 권한이 없으면 무시한다.
- 예외 처리: 권한 확인 예외 → 권한 없음. 득점 방송 예외 → 로그 후 로컬 연출, 득점 루틴 계속. 선수 리셋 지시 예외 → 로그 후 로컬 위치 리셋. 공 순간이동 예외 → 로그(로컬 위치는 이미 이동).
- 동작 변화 없음. RFC: `docs/superpowers/specs/2026-11-17-match-authority-design.md`.
- 검증: Unity Editor(Unity MCP) EditMode 전체 347/347 통과. 새 테스트는 `MatchNetworkTests`와 `BallControllerNetworkTests`의 공 리셋. 온라인 득점 연출(양쪽), 득점 뒤 공·선수 리셋, 일시정지 표시는 다음 빌드에서 수동 확인해야 한다.

## 2026-11-17 공 권한 경계

- `Ball/` 폴더는 더 이상 `ExperimentalNet` 타입을 참조하지 않는다.
- `BallController`의 권한 확인과 소유자 복제는 `Ball/IBallNetwork`로 주입된다(`HasAuthority`, `SetNetwork`). `NetworkBall`이 스폰 때 자기 자신을 넣고 디스폰 때 뺀다. `GameManager`, `GoalTrigger`, `NetworkCombatReceiver`의 정적 `NetworkBall.LocalHasAuthority`는 경기 흐름 범위라 그대로 둔다.
- `PlayerBallHandler`의 경로 판단·동작 전송·킥 방송·원격 이동 속도는 `Ball/IPlayerBallNetwork`로 분리했다. `NetworkPlayerAgent`가 스폰 때 `ExperimentalNet/NetworkPlayerBallLink`를 넣는다. NGO 상태에서 역할을 고르는 규칙은 순수 `PlayerBallNetworkRoles.Resolve`다. `BallActionKind`는 `Ball/BallActionKind.cs`로 옮겼다(값 그대로).
- 예외 처리: 권한 확인이 예외를 던지면 권한 없음으로 보고 공을 바꾸지 않는다. 소유자 방송·동작 전송 예외는 로그만 남기고 로컬 상태를 유지한다. 킥 방송이 실패하면 로컬 연출로 대신 보여준다.
- 동작 변화 없음. RFC: `docs/superpowers/specs/2026-11-17-ball-authority-design.md`.
- 검증: Unity Editor(Unity MCP) EditMode 전체 335/335 통과. 새 테스트는 `BallControllerNetworkTests`, `PlayerBallHandlerNetworkTests`, `PlayerBallNetworkRolesTests`. 게스트 슛·패스·로브·차지·스프린트 드리블과 킥 연출·카메라 흔들림은 다음 빌드에서 수동 확인해야 한다.

## 2026-11-17 캐릭터 상태 권한 경계

- `Characters/` 폴더는 더 이상 `ExperimentalNet` 타입을 참조하지 않는다.
- `CharacterAnimator`는 P2P 연출 타입 대신 `Characters/CharacterActionPose`로 모션을 재생한다(`PlayActionPose`, `CancelActionPose`). P2P 동작 변환은 `P2pPresentationRouting.TryGetPose`가 하고, 알 수 없는 값(손상·새 버전 패킷)은 재생하지 않는다.
- `CharacterState`의 기절 권한·넉백 전달·회피 무적 보고는 `Characters/ICharacterStateNetwork`로 분리했다. `NetworkPlayerAgent`가 스폰 때 `ExperimentalNet/NetworkCharacterStateLink`를 넣고 디스폰 때 뺀다. 주입이 없으면 오프라인으로 동작한다.
- 예외 처리: 네트워크 호출은 로컬 기절·무적을 먼저 적용한 뒤 부르고, 예외가 나면 로그만 남긴다. 넉백 전달이 실패하면 로컬로 대신 밀지 않는다.
- 동작 변화 없음. RFC: `docs/superpowers/specs/2026-11-17-character-state-authority-design.md`.
- 검증: Unity Editor(Unity MCP) EditMode 전체 316/316 통과. 새 테스트는 `CharacterStateNetworkTests`와 `P2pPresentationDispatcherTests`의 포즈 변환. 온라인 피격 넉백과 게스트 회피 무적이 호스트 판정에서 인정되는지 다음 빌드에서 수동 확인해야 한다.

## 2026-11-17 경기 리셋 인터페이스

- 킥오프·득점·종료 리셋은 `Match/IMatchResettable`(`ResetForMatch(MatchResetScope)`)을 구현한 컴포넌트가 스스로 처리한다. `Match/MatchReset.Apply`가 선수 오브젝트의 모든 구현을 부르고, 한 컴포넌트가 예외를 던져도 로그를 남기고 나머지를 계속 리셋한다.
- `Kickoff` 범위: `CharacterState`, `CharacterLocomotion`, `PlayerInput`, `PlayerBallHandler`, `CombatController`. `NewMatch` 범위: `PowerGauge`, `PowerActivationController`. `GameManager`는 더 이상 각 시스템 타입을 알지 않으며, 새 경기 게이지 리셋은 씬 전체 검색 대신 등록된 선수에게 적용한다.
- 버그 수정: 온라인 게스트가 소유한 선수는 킥오프 때 소유자 쪽에서 공 입력만 리셋되어 스태미나·회피/전투 쿨다운·잡기·직접 P2P 스턴·준비된 입력이 남았다. `NetworkPlayerAgent.ServerRequestKickoffReset`(이전 `ServerRequestTeleport`)이 소유자 쪽에서도 같은 `Kickoff` 리셋을 실행한다.
- 검증: Unity Editor(Unity MCP) EditMode 전체 303/303 통과. 새 테스트는 `MatchResetApplyTests`다. 온라인 게스트가 스태미나를 다 쓴 상태에서 득점이 나면 킥오프 뒤 스태미나가 가득 차는지 수동 확인해야 한다.

## 2026-11-17 로비 컨트롤러 정리와 방 나가기 예외 수정

- 호스트가 경기 중 방을 나갈 때 나던 `ArgumentException: A room ID is required.`를 고쳤다. `ReleaseRoomAsync`가 방 ID를 비우기 전에 직접 P2P 신호·메시를 먼저 멈추고, `ConfigureP2pPeers`는 메시가 없거나 방 ID가 비었거나 네트워크가 꺼지는 중이면 아무것도 하지 않는다(`P2pParticipantRoster.CanConfigureMesh`).
- 경기 시작 조건은 순수 `ExperimentalNet/LobbyStartGate`(`LobbyStartInputs` 스냅숏 → 막힌 이유 문구), 직접 P2P 참가자·준비 목록 규칙은 순수 `ExperimentalNet/DirectP2p/P2pParticipantRoster`가 맡는다. `LobbyController`는 결과만 NetworkList에 적용한다. 안내 문구와 우선순위는 그대로다.
- 런타임에서 쓰이지 않던 `P2pMatchStartGate.CanStart`를 지웠다. 준비 보고 검증(`CanAcceptReadinessReport`)은 남았다.
- 검증: Unity Editor(Unity MCP) EditMode 전체 296/296 통과. 새 테스트는 `LobbyStartGateTests`, `P2pParticipantRosterTests`다. 실제 방 나가기는 새 빌드에서 호스트·게스트 각각 경기 중 나가기로 콘솔 예외가 없는지 수동 확인해야 한다.

## 2026-11-17 격투 권한 경계 2단계

- `Combat/` 폴더는 더 이상 `ExperimentalNet` 타입을 참조하지 않는다. `CombatController`는 833줄에서 596줄로 줄었다.
- 직접 P2P 수신(방어자 쪽 판정, 결과 연출, 잡기 세션), 호스트의 확정 피격 확인, 사람 → AI 접촉 확인은 `ExperimentalNet/Combat/NetworkCombatReceiver`가 맡는다. `NetworkPlayerAgent.CombatReceiver`로 만들어지고, `DirectP2pCombatSync`, `P2pPresentationDispatcher`, `NetworkPlayerAgent`, `NetworkCombatAuthority`가 이를 호출한다.
- 잡기 시작·취소·탈출 제한도 `ICombatAuthority`(`Submit(Grab)`, `NotifyGrabCancelled`, `AllowsLocalGrabEscape`)를 거친다. 잡기는 기존처럼 직접 P2P로만 전송하고, NGO 요청·방송은 없다.
- `CombatController`의 새 공개 메서드는 `Config`, `ApplyHitToSelf`, `TryResolveConfirmedContact`, `PlaySlideDustLocal`이다. AI 접촉 쿨다운은 `CombatController`에 남아 `ResetCombatState`에서 함께 초기화된다. 게임 동작과 수치는 바꾸지 않았다.
- 검증: Unity Editor(Unity MCP) EditMode 전체 269/269 통과. 새 테스트는 `CombatControllerRemoteHitTests`와 `CombatControllerAuthorityTests`의 잡기 테스트다. `NetworkCombatReceiver`의 대부분은 NGO 스폰이 필요해 자동 테스트하지 못했다. 새 Windows 빌드로 직접 P2P 1v1 잡기·탈출·잡기 취소, 사람 → AI 펀치·태클, 피격 연출을 수동으로 확인해야 한다.

## 2026-11-17 피격 판정 규칙 통합

- 동작 종류 enum은 `CombatActionKind` 하나다(`Punch 0`, `SlideTackle 1`, `CrossPunch 2`, `PowerStun 3`, `Grab 4`). `P2pCombatActionKind`와 변환 함수는 없앴다. NGO RPC 값은 그대로이고, 직접 P2P 패킷은 같은 값을 보내며 패킷 버전을 2로 올렸다. 예전 빌드와 직접 P2P로 함께 플레이할 수 없다. 새 동작은 enum 맨 뒤에만 추가한다.
- `Combat/CombatHitRules`가 동작별 피격 프로필(넉백, 스턴, 공 해제, 막기 종류, 게이지 보상, 피격 연출 여부), 막기 → 회피 판정 순서, 피격 방향·이펙트 위치를 맡는다. 오프라인/호스트 `Hit()`, 직접 P2P `ResolveP2pInteraction`, 확정 피격 미러링, P2P 결과 연출이 같은 규칙을 쓴다. 파워스턴 0.7초는 `CombatHitRules.PowerStunDuration`에 있다.
- 게임 동작과 수치는 바꾸지 않았다. 마지막 적용 단계(`ApplyHit`/`ApplyDirectP2pHit`, 연출·보상 경로)와 타겟 탐색, P2P 접촉 지연 표, 잡기 판정은 그대로다.
- 검증: Unity Editor(Unity MCP) EditMode 전체 253/253 통과. 새 테스트는 `CombatActionKindTests`, `CombatHitRulesTests`다. 새 Windows 빌드로 직접 P2P 1v1의 펀치·크로스펀치·태클·파워스턴·잡기·막기·회피를 수동으로 확인해야 한다.

## 2026-11-17 격투 권한 경계

- `CombatController`의 펀치·크로스 펀치·슬라이딩 태클·파워스턴은 `ICombatAuthority.Submit` 한 곳을 거친다. 오프라인, 게스트→호스트 RPC, 호스트 판정+방송, 직접 P2P 중 어느 경로로 갈지는 동작할 때마다 `CombatRoutePolicy`가 고른다. 피격 연출 방송과 파워 게이지 지급도 권한 구현이 처리한다. 동작과 수치는 바꾸지 않았다.
- 온라인 선수는 `NetworkPlayerAgent`가 스폰 시 `NetworkCombatAuthority`를 주입하고 디스폰 시 해제한다. 프리팹과 씬은 바꾸지 않았다. `CombatActionKind` enum은 `Combat/CombatActionKind.cs`로 옮겼고, RPC 직렬화 값은 그대로다.
- 남은 범위: 직접 P2P 수신 쪽 메서드(`ResolveP2pInteraction` 등), 잡기, AI 접촉 확인은 여전히 `CombatController`가 `NetworkPlayerAgent`를 직접 참조한다. P2P 접촉 지연 값은 `NetworkCombatAuthority`에 하드코딩되어 있다.
- 검증: Unity 6000.5.3f1 batch mode EditMode 전체가 통과했다. 새 테스트는 `CombatRoutePolicyTests`, `CombatControllerAuthorityTests`다. `NetworkCombatAuthority` 자체는 NGO 스폰이 필요해 자동 테스트하지 못했다. 오프라인 Play Mode, 사람 1+AI 3, Host+Guest 직접 P2P, 호스트의 AI 공격을 수동으로 확인해야 한다.

## 2026-11-15 호스트 공 판정

- 호스트가 사람·AI의 공 획득과 해제, 드리블, 슛·패스 물리, 득점과 킥오프 공 리셋을 처리한다. 기존 NGO `NetworkTransform`이 위치·회전을 보내고, `NetworkBall`이 소유자와 소유 변경 번호를 함께 복제한다.
- 게스트는 차지 게이지와 킥 모션을 즉시 표시한다. 호스트는 현재 소유 상태에 해당하는 입력만 적용하며, 확정된 슛의 소리·이펙트는 한 번 재생한다.
- WebRTC 선수 이동과 방어자 기준 사람 간 피격 판정을 사용한다. 호스트는 피격 보고를 확인하고 해당 소유 상태에 대한 공 방출을 적용한다. AI가 대상인 일반 펀치·태클 접촉은 호스트가 확인한다.
- Unity EditMode 210개와 Windows 개발 빌드가 통과했다. 같은 PC의 별도 Windows 실행 파일에서 사람 1명 + AI 3명의 공 획득·드리블·슛과 사람 1대1의 게스트 슛, 호스트 태클로 인한 게스트의 공 방출, 득점 동기화, 킥오프 공 리셋을 확인했다. 득점 테스트는 공을 골 트리거에 배치해 실행했다.
- 물리적으로 분리된 두 PC의 온라인 방에서 공 경합과 태클, 차지 슛·패스의 체감 지연을 확인해야 한다.

## 2026-12-30 창고 경기장 겉모습 개편

- 기본 구장(`WarehouseArenaPreview`)의 코트 도색, 팀 색 벽화, LED 광고판, 유리 펜스, 관중석, 창과 천창, 조명을 새로 만들었다. 왼쪽(서쪽)은 파랑, 오른쪽(동쪽)은 빨강이다. 충돌체, 골대, 득점 판정, 스폰 위치는 바꾸지 않았다.
- 메시·텍스처·재질은 모두 `Assets/_Game/Scripts/Editor/Arena`의 코드가 만들며 외부 에셋은 없다. 결과물은 `Assets/_Game/Environment/WarehouseArena/Generated`에 있다. 직접 고치지 말고 코드를 고친 뒤 `Tools/Futsal/Arena/Rebuild Warehouse`, 이어서 `Bake Warehouse Lighting`을 실행한다.
- 원본 FBX의 렌더러는 모두 꺼 두었고, 철골과 셔터는 질감을 입힌 메시로 옮겨 담았다. 새 겉모습은 `Arena Geometry` 스케일을 따라가지 않으므로, 코트 크기를 바꿀 때는 `WarehouseArenaLayout.cs` 치수도 함께 바꾸고 다시 만든다.
- 조명은 라이트맵, 라이트 프로브, 반사 프로브로 굽고, 실시간 조명은 그림자를 만드는 방향광 하나만 남겼다.
- LED 광고판은 높이 2m, 옆면 71m, 골대 뒤 35m다. 이후 유료 광고를 넣을 자리다. 유리 펜스(2~4m)와 관중석 첫 줄(1.5m)은 `WarehouseArenaLayout.cs`의 `BoardHeight`, `GlassTop`, `FirstSeatRow`로 정한다. 문구는 네 판을 한 바퀴로 이어 흐르며, 벽 충돌체 높이는 그대로 2m라 그보다 높은 공은 유리를 통과한다.
- 표면 질감은 `ArenaSurfacePainter.cs`(강판, 콘크리트, 도장 금속, 벽돌, 코트 요철)와 `ArenaScuffs.cs`(신발 자국)가 그린다.
- 메뉴 배경 `Resources/Pregame/WarehouseBackdrop.jpg`는 경기장을 바꾼 뒤 `Tools/Futsal/Arena/Capture Menu Backdrop`으로 다시 찍는다.

## 2026-11-13 창고형 풋살장 프리뷰

- `Assets/_Game/Scenes/WarehouseArenaPreview.unity`의 창고형 코트는 72×36m 테스트 크기다. `Arena Geometry`의 X/Z 스케일을 조절하면 36×18m 원본 모델과 바닥·벽 충돌체가 함께 변경된다. 모델은 `Assets/_Game/Environment/WarehouseArena/WarehouseArena.fbx`, Blender 원본은 `ArtSource/Maps/WarehouseArena_Blockout.blend`에 있다.
- 프리뷰는 `SampleScene`을 복제하여 기존 바닥·벽 충돌체, 골대 프레임과 득점 트리거를 사용한다. 2026-12-28부터 기본 구장이며, 빌드는 이 씬으로 시작한다. `SampleScene`은 빌드 목록의 두 번째로 남겨 둔다.
- 골대 입구는 코트 중앙 기준 X=±30m이며 기둥 중심 간격은 9m, 크로스바 중심 높이는 2.6m다. 코트 크기를 다시 조절할 때 골대 프레임·그물·득점 트리거·조준 기준점과 조명 배치를 함께 확인한다. 킥오프 및 자동 스폰 위치는 기존 값을 사용한다.

## 2026-08-13 Direct WebRTC P2P replacement

- The legacy `ExperimentalNet/P2P` coordinator, registry, four-channel gameplay path, reconnect/recovery path, and setup signaling have been removed. MPS/NGO provides room state, addressed signaling relay, and host-owned ball and match state.
- `Signaling`, `DirectP2p`, and `GameplayTransport` now provide room-scoped bounded signaling, one ordered/reliable `gameplay-v1` WebRTC channel per peer pair, a one-to-six full mesh, and typed direct gameplay packets. STUN remains `stun:stun.l.google.com:19302`; no TURN configuration or Relay gameplay fallback exists.
- `DirectP2pMovementSync` and `DirectP2pCombatSync` use `IGameplayTransport` for movement and human combat. `P2pPresentationDispatcher` handles combat presentation.
- The MPS session ID scopes the mesh. One MPS participant may start without a remote link; two through six require every participant in the complete mesh-ready and `Game ready` lists. Host rejects readiness reports from a different session or unknown peer.
- Verification: Unity Console C# errors `0`; focused direct-P2P EditMode fixtures passed `43/43`; the full Unity EditMode suite passed `200/200` (Test Runner result). `git diff --check` passed. These checks do not prove Play Mode, Host+Guest, MPS room, WebRTC Offer/Answer/ICE, `gameplay-v1` open, two/three/six-player gameplay, or internet traversal.
- Remaining manual gates: wired LAN Editor-to-Editor 1:1 negotiation and `gameplay-v1` open; Editor-to-Windows 1:1; two-player MPS `Game ready`/start; three then six-player mesh with movement/combat/ball; separate-internet validation only after separately authorized TURN setup.

## 2026-11-14 경기 전 메뉴와 통합 온라인 방

- `온라인 플레이`의 공개 방 검색, 공개·비공개 방 생성, 코드 참가가 Unity MPS 세션 한 경로를 사용한다. 방에는 팀·AI 슬롯과 준비 상태가 표시되고, 호스트는 연결된 참가자와 준비 조건을 확인한 뒤 방을 잠그고 경기를 시작한다. 개발용 직접 IP 접속은 `LAN TEST`에서 사용할 수 있다.
- MPS와 NGO는 Unity Relay를 통해 방과 연결 협상 메시지를 전달한다(연결 방식은 2026-12-28 항목 참고). WebRTC ICE는 LAN 후보와 STUN 후보를 시도하고 TURN 설정이 있으면 중계 후보를 함께 사용한다. 개발용 LAN 테스트는 로컬 후보를 사용한다.
- TURN 테스트는 실행 환경의 `FUTSAL_TURN_URLS`, `FUTSAL_TURN_USERNAME`, `FUTSAL_TURN_CREDENTIAL`을 사용한다. TLS 우회를 검증하려면 공인 인증서와 접근 가능한 TURN TCP/TLS 리스너가 필요하다. `FUTSAL_TURN_FORCE_RELAY=1`로 직접 후보를 제외한 중계 경로를 시험할 수 있다. 배포 환경에서는 실행 파일에 공용 장기 비밀을 포함하지 않고 단기 자격 증명을 제공해야 한다.
- Unity 6000.5.3f1의 EditMode 218개와 Windows 개발 빌드가 통과했다. 같은 PC의 별도 Windows 프로세스에서 공개 목록과 비공개 코드 참가, 재입장, 정원 초과, 팀 선택과 준비, 양쪽 킥오프, 경기 후 홈 복귀를 확인했다. `selected_ice`에서 직접 UDP와 강제로 사용한 로컬 coturn 중계 UDP를 확인했다. 닿지 않는 TURN을 강제로 지정하면 방에는 들어오지만 경기를 시작할 수 없다.
- 같은 Wi-Fi에서 기기 간 통신이 차단된 상태, 다른 인터넷 회선 및 UDP가 차단된 환경은 실제 장비에서 `selected_ice`와 킥오프를 확인해야 한다. 방 접속이 성공해도 경기 연결이 실패할 수 있으며, 이 경우 시작을 제한하고 재입장 안내를 표시한다.

## 2026-08-11 P2P room auto-connect and game-ready gate

- An addressed `Ready` signal that reaches a participant before its peer registry has received the participant list is retained only until that peer coordinator is created. Offer/answer/ICE messages are still rejected unless their coordinator already exists.
- Joining an MPS Relay room continues to start direct P2P negotiation automatically. Once the direct gameplay mesh is ready, each participant separately toggles `Game ready`; the Host can start only when every participant is game-ready. Any host team-slot edit clears those acknowledgements.
- Verification: Unity 6000.5.3f1 produced `Builds/p2p-auto-connect-20260811/FutsalGame.exe` successfully (return code `0`). The batch Test Runner exited `0` but did not create its requested result XML, so it is not treated as EditMode pass evidence. An actual Host+Guest room join must still confirm the participant no longer reports an unexpected peer signal and that start remains blocked until both players toggle `Game ready`.

## 2026-08-11 R power primary effects with direct P2P

- Armed R + LMB now performs a powered primary action. With real ball ownership it releases the normal minimum pass force plus the same upward force, so the Rigidbody follows a visible lob trajectory. Without the ball it selects the closest forward target in the normal basic-punch range and applies a zero-knockback 0.7-second stun; an unavailable or invulnerable target leaves the armed gauge intact.
- `LobPass` now uses the host ball action flow and the existing upward Rigidbody impulse. `PowerStun` uses the defender-resolved combat request/result flow and the target's stunned input and movement gates.
- `NetPlayer` now uses the existing `PowerGauge` with `DefaultPowerGaugeConfig`; `PlayerInput` therefore creates the existing `PowerActivationController` for the locally owned network player. No second gauge, transport, animation, VFX, or Input System asset change was added.
- Verified through Unity MCP: focused contracts/effects and the full EditMode suite `158/158` passed. Manual gate remains: two clients with the direct P2P channel ready must verify R+LMB lob velocity/trajectory and remote 0.7-second input suppression, including no-target, dodge/invulnerability, and re-arming cases.

## 2026-08-08 Power gauge

- `Player`와 `Opponent`는 `DefaultPowerGaugeConfig`를 참조하는 `PowerGauge`를 사용한다. 기본값은 최대 100, 경기 중 자연 충전 초당 1이며 기본 펀치 10, 크로스 펀치/슬라이딩 태클 15, 방어/회피 10이다.
- 보상은 실제 타격·방어 성공·회피 성공에만 적용한다. 잡기는 규칙에서 비활성화되어 있으며, 항목과 수치는 ScriptableObject 규칙으로 변경할 수 있다.
- 게이지는 최대치에서 유지되고 새 경기 시작에서만 초기화된다. 스코어 후 킥오프에서는 유지되며, HUD의 스태미나 바 위에 표시된다.
- 가득 찬 게이지에서 R을 누르면 강화 대기 상태가 된다. R 재입력 또는 C는 게이지를 보존한 채 대기를 취소하고, 좌/우클릭·Q·E·F·Shift 2연타가 실제로 시작된 경우에만 전량 소비한다. 이번 단계는 강화 컨텍스트 전달 기반만 제공하며 효과 수치와 P2P 패킷은 바꾸지 않는다.
- Unity EditMode 전체 142/142 통과. 실제 Play Mode에서의 R/C·각 행동 소비·HUD 구분과 2클라이언트 P2P 보상 경로는 별도 수동 확인이 필요하다.

## 2026-07-20 Update

- Combat tuning is separated into `CombatConfig` ScriptableObject data with `DefaultCombatConfig.asset` linked from scene and `NetPlayer` combat components.
- Ball possession, dribble, shot, and physics tuning is separated into `BallConfig` ScriptableObject data with `DefaultBallConfig.asset` linked from scene/player ball components.
- `Ball` now has an explicit `BallController` in the active scene instead of relying only on runtime attachment from `PlayerBallHandler`.
- `PlayerBallHandler` remains the compatibility facade for `CurrentOwner`, `HasBall`, `Shoot`, `ForceRelease`, `ClearPossession`, `IsCharging`, and `ChargeAmount01`.
- Player-specific initial acquisition, delayed reacquisition, release bookkeeping, and ownership cleanup now live in `BallPossessionController`; charge, shoot, dribble placement, and presentation remain in the facade.

## 2026-07-25 Unified input scene wiring

- `SampleScene` uses the single `GameplayInputReader` on `Player`, backed by `Assets/_Game/Settings/InputSystem_Actions.inputactions`.
- `PlayerInput`, `GameManager`, `CameraViewSwitcher`, and `ViewHintUI` all reference that same scene reader. `NetPlayer` no longer owns a second reader, so it cannot disable the shared action map; an unassigned player resolves the scene reader at runtime.
- `F5` now alternates ownership of the main camera between `ThirdPersonActionCamera` and the legacy `CameraViewSwitcher` view; the hint reports the active view.
- Verified in Unity EditMode: the full suite `56/56` passed, including actual arrow-key movement and right-Shift press/hold/release through the Input System test device.
- Manual Play Mode follow-up remains: confirm pause, camera-toggle hint/toggle, movement/actions, and no missing-reference messages using the active scene reader.

## 2026-07-26 Contextual player actions

- `InputSystem_Actions.inputactions` now exposes context-neutral `PrimaryAction`, `SecondaryAction`, one-touch Alt composites, `CancelAction`, `ContextQ`, `Grab`, `ContextF`, and Space `Dodge`. The retained WASD/arrow and both Shift bindings remain rebindable defaults.
- `GameplayInputReader` suppresses Primary/Secondary while their Alt one-touch composite is active, so action routing never receives the same click as both a direct and prepared action.
- `PlayerInput` keeps movement and sprint input only. `ContextualPlayerActionRouter` chooses pass-charge versus punch from ball possession, keeps secondary-without-ball/Q/E/F deferred, and clears pending state through `C`, disable, and match reset.
- `OneTouchIntentBuffer` retains the latest prepared pass or shot. `OneTouchActionExecutor` immediately executes it with possession, whiffs with only the existing shoot animation without possession, and consumes it only after a successful with-ball action.
- Verified in Unity EditMode: focused contextual-input regression tests and the full `60/60` suite passed. Manual Play Mode confirmation remains for no-ball whiff presentation and automatic prepared-action consumption after later possession.

## 2026-07-26 Possession input context

- `BallController` remains the authority for actual ball ownership. `PossessionInputContext` separately evaluates the effective player-input context without changing ownership, physics, combat, or animation state.
- While Sprint is held, a free ball inside the existing configured acquisition range retains the pass/shot input context for `0.65` seconds after ownership drops. An opponent owner or an out-of-range ball ends that input grace immediately.
- Primary/secondary ball actions are latched at press. If sprint touch has temporarily released the ball, a held possession-context mouse input waits for real reacquisition instead of becoming a punch or starting a new no-ball action.
- A no-ball primary punch or F tackle starts a `0.40`-second transition window. Further no-ball combat input remains available and refreshes that timer. Only actual ownership gained during the window blocks LMB/RMB and Alt mouse ball actions until the window ends, preventing combat spam from becoming an immediate pass or shot. F remains a no-op while possession context is active.
- Q spends the same 30 stamina as dodge and opens a `1.50`-second defense window regardless of ball possession. An actual punch, cross punch, tackle, or grab attempt inside the window is blocked and selects Right, Back, or Left Block from the attacker's clockwise angle around the defender. A blocked tackle resolves that target's full slide contact across later physics ticks; an evaded tackle remains eligible for a later overlap check. `DefenseController.TryBlockTackle` currently falls back to the directional block animation and is the extension point for a dedicated tackle-block animation and response. The current implementation is defense-only; the planned no-ball counterattack is not implemented yet.
- Automated coverage is limited to the pure possession-context timer/suppression rules. Manual Play Mode follow-up remains required for sprint-touch recovery, held/released mouse behavior across recovery, combat rapid-input recovery, and F's possession no-op behavior.

## 2026-07-24 Update

- `CharacterLocomotion` owns stamina, sprint drain/regeneration, dodge timing, and dodge availability; `CharacterMotor` remains responsible for applying the resolved movement and dash velocity.
- Dodge grants temporary invulnerability through `CharacterState`; combat rejects punch/slide attempts while dodging and ignores hits against an invulnerable target.
- Ball dribble placement now uses bounded smooth follow and rolling rotation. Shots preserve owner momentum, add force-scaled loft, and receive a short first-touch bonus after possession.
- `SimpleAIController` predicts free-ball motion, commits to a brief dribble before shooting, defends goal-side when distant, and can dodge an incoming slide.
- `AbilityCooldownUI` reads `CharacterLocomotion` to render stamina and dodge status alongside the combat cooldowns.

## 2026-07-19 Update

- Keyboard movement now combines WASD and arrow keys into a single normalized `Vector2` before passing player intent to `CharacterLocomotion`.
- Player movement responsibility is split across `CharacterMovementConfig`, `CharacterMovementUtility`, `CharacterLocomotion`, and `CharacterMotor`. `CharacterMotor` now applies resolved movement profiles to Rigidbody movement/rotation instead of owning input intent or profile selection.
- Third-person camera yaw now prefers locomotion intent, uses quick-turn handling for side turns while leaving near-180 degree reversals on the normal rotation limit, and only applies ball-assist yaw while movement input is active.
- Combat and charged shots now accept locked action directions from input time while preserving no-argument AI fallbacks.
- `CameraViewSwitcher` now defers to `ThirdPersonActionCamera` when the action camera is enabled, preventing competing `LateUpdate` camera pose writes.

## 현재 요약

- 로컬 3D 풋살 프로토타입이 구현되어 있다.
- 캐릭터 이동, 공 소유/슛/패스, 전투, 득점/리셋, HUD가 기본 동작한다.
- 카메라는 Futsal 전용 정책 코드와 Cinemachine backend를 함께 사용한다.
- Netcode/LAN 코드는 `ExperimentalNet` 아래의 실험 코드로 유지한다.

## 사용 중인 주요 기술

- Unity 3D / URP
- New Input System
- UGUI
- Cinemachine 3.1.7
- Netcode for GameObjects
- Unity MCP

## 구현 상태

### Match

- `Assets/_Game/Scripts/Runtime/Match/GameManager.cs`
  - `Kickoff`, `Playing`, `GameOver` 경기 상태
  - 카운트다운, 경기 시간, 점수, 일시정지, 재시작
  - 득점 후 캐릭터와 공 리셋

- `Assets/_Game/Scripts/Runtime/Match/GoalTrigger.cs`
  - 공 골인 트리거 처리

### Characters

- `Assets/_Game/Scripts/Runtime/Characters/CharacterMotor.cs`
  - `Rigidbody` 기반 이동/회전
  - 스턴 중 이동 제한
  - 슬라이딩 dash 속도 적용

- `Assets/_Game/Scripts/Runtime/Characters/Movement/`
  - `CharacterMovementConfig` ScriptableObject balance data
  - `CharacterLocomotion` movement intent, action direction, and profile selection
  - `CharacterMovementUtility` pure movement/input direction calculations

- `Assets/_Game/Scripts/Runtime/Characters/CharacterState.cs`
  - 캐릭터 상태 관리

- `Assets/_Game/Scripts/Runtime/Characters/CharacterAnimator.cs`
  - 이동/전투 상태와 애니메이션 연동

### Ball and Combat

- `Assets/_Game/Scripts/Runtime/Ball/PlayerBallHandler.cs`
  - Compatibility facade for ball ownership, dribble positioning, charge state, shooting, and forced release

- `Assets/_Game/Scripts/Runtime/Ball/BallConfig.cs`
  - ScriptableObject balance data for possession, dribble, shot, and ball physics tuning

- `Assets/_Game/Scripts/Runtime/Ball/BallController.cs`
  - Ball physics ownership, current owner, possession release, and free-ball restore

- `Assets/_Game/Scripts/Runtime/Ball/BallPossessionController.cs`
  - Player-specific acquisition, release delay, ownership release, and cleanup rules behind `PlayerBallHandler`

- `Assets/_Game/Scripts/Runtime/Ball/BallInteractionController.cs`
  - Sprint-touch timing, direction-based pass release, charged-shot state, and interaction cancellation behind `PlayerBallHandler`
  - Verified by `BallInteractionControllerTests` and the Unity EditMode suite (`37/37 passed` on 2026-07-22)

- `Assets/_Game/Scripts/Runtime/Ball/BallImpactEffect.cs`
  - 공 충돌 이펙트 처리

- `Assets/_Game/Scripts/Runtime/Combat/CombatController.cs`
  - Punch, tackle, cooldown, hit, knockback, ball release, and effects orchestration

- `Assets/_Game/Scripts/Runtime/Combat/CombatConfig.cs`
  - ScriptableObject balance data for punch, tackle, hit stun, knockback, and direction assist tuning

### Camera

- `Assets/_Game/Scripts/Runtime/Camera/ThirdPersonActionCamera.cs`
  - context 수집, CameraDirector 실행, plan 조립, backend 적용만 담당하는 thin orchestrator
  - 이동 방향 우선 yaw, 회전 deadzone/max speed, 약한 ball assist, FOV boost clamp, no-roll rig pose, capped shake 규칙은 분리된 resolver가 유지

- `Assets/_Game/Scripts/Runtime/Camera/Core/`, `Modes/`, `Resolvers/`, `Backends/`
  - `CameraContext`는 `BallController.CurrentOwner`를 기준으로 대상 플레이어의 공 소유 사실을 전달하며, `CameraModeResult`와 framing profile은 mode 공통 Core 계약으로 둔다.
  - default third-person과 possession base mode가 framing을 선택하고, aim/position/FOV/effect resolver 및 Unity/Cinemachine backend가 그 결과만 적용한다.

- `Assets/_Game/Scripts/Runtime/Camera/CinemachineActionCameraBackend.cs`
  - Cinemachine follow rig target, framing 거리/높이, pitch aim offset, lens FOV, impulse 전달 adapter

- Active scene camera 구성
  - `Main Camera`: `CinemachineBrain`, `ThirdPersonActionCamera`, `CinemachineActionCameraBackend`
  - `Futsal Cinemachine Third Person Camera`: `CinemachineCamera`, `CinemachineThirdPersonFollow`, `CinemachineHardLookAt`, `CinemachineImpulseListener`
  - `CameraViewSwitcher`는 Main Camera transform 충돌 방지를 위해 비활성화 상태

### UI, Audio, VFX

- `Assets/_Game/Scripts/Runtime/UI/`
  - 경기 UI, 차징 게이지, 쿨다운 HUD, 시점 힌트 표시

- `Assets/_Game/Scripts/Runtime/Audio/AudioManager.cs`
  - 게임 오디오 호출 관리

- `Assets/_Game/Scripts/Runtime/VFX/`
  - 파티클 자동 제거, 골망 처리

### ExperimentalNet

- `Assets/_Game/Scripts/Runtime/ExperimentalNet/`
  - LAN Host/Join, 방 슬롯 UI, 간단 NetworkTransform 실험
  - 온라인 기능 확장은 별도 승인 전까지 보류

## 주요 에셋

- `Assets/_Game/Scenes/SampleScene.unity`
- `Assets/_Game/Prefabs/NetPlayer.prefab`
- `Assets/DefaultNetworkPrefabs.asset`
- `Assets/_Game/Settings/InputSystem_Actions.inputactions`
- `Packages/manifest.json`
- `Packages/packages-lock.json`

## 최근 검증

- EditMode: `35/35 passed` through Unity MCP on 2026-07-21.
- PlayMode Test Runner: `FutsalGame` suite `Passed` 반환, summary count는 `0`
- Play Mode smoke:
  - Cinemachine Brain active camera: `Futsal Cinemachine Third Person Camera`
  - FOV: `85.00`
  - Aim: `CinemachineHardLookAt`
  - Unity console game error/warning: 0

## 남은 확인 항목

- Play Mode에서 실제 키보드 조작, 득점, 리셋 흐름 수동 확인
- LAN Host/Join 수동 확인
- `CameraViewSwitcher`를 제거할지, Cinemachine priority 전환 방식으로 재구성할지 결정
- 캐릭터 컨트롤 기준을 `Rigidbody`로 유지할지 `CharacterController`로 바꿀지 결정

### 2026-07-22 Manual camera look

- `MouseLookInput`은 매치 활성 중 마우스 delta를 읽고 커서를 잠근다.
- `CameraLookController`는 yaw/pitch, 감도, Y축 반전, pitch 제한을 소유한다. 마우스 이동은 캐릭터 이동이나 facing을 바꾸지 않는다.
- `ThirdPersonActionCamera`는 이 상태를 `PositionResolver`에 전달해 direct-camera와 Cinemachine follow-rig 경로에 적용한다.
- Cinemachine follow rig은 yaw만 회전한다. pitch는 `CinemachineHardLookAt.LookAtOffset`으로 전달하므로 상하 시선 조작이 카메라 리그의 높이를 끌어올리지 않는다.
- 카메라 모드는 프레이밍만 선택한다. 이동 기반 heading, quick-turn yaw, ball-assist yaw와 `AimResolver`는 제거했다.
- `ThirdPersonActionCameraSettings.asset`은 Unity SerializedObject로 yaw/pitch 감도 `0.12`, Y축 기본 방향, pitch `-35`~`65`도, aim offset 최대 `2.4`, 기본 거리 `6.4`, 높이 `3.5`로 설정했다.

### 2026-07-23 Mouse charge pass and shot

- `InputSystem_Actions.inputactions`은 기본적으로 좌클릭 차지 패스, 우클릭 차지 슛, `C` 차지 취소를 제공하며, 행동별 기본 바인딩은 향후 런타임 재지정과 저장의 기준값이다.
- `PlayerInput`은 버튼 해제 순간의 카메라 수평 전방 방향만 `PlayerBallHandler`에 전달한다. 차지 중 마우스 시점 전환은 다음 해제 방향에 반영되고 캐릭터 facing은 바꾸지 않는다.
- `BallInteractionController`는 동시에 하나의 `Pass` 또는 `Shot` 차지만 보유한다. 취소 또는 다른 행동 해제는 소유 공을 발사하지 않는다.
- `BallConfig`은 패스 차지 힘 `3.5`~`7.0`, 슛 차지 힘 `3.5`~`13.0`, 최대 차지 시간 `1.0`초를 사용한다.
- Unity MCP EditMode 전체 `40/40 passed`; Play Mode에서 활성 Cinemachine 카메라, `PlayerInput`의 바인딩 에셋 참조, 콘솔 오류/경고 0을 확인했다. 실제 마우스 조작감은 수동 확인이 필요하다.
