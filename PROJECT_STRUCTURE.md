# Futsal Brawl 프로젝트 구조

업데이트: 2026-07-18
기준 브랜치: `develop_merge`

현재 체크아웃 기준의 파일 배치 규칙만 기록한다. 세부 구현 상태는 `IMPLEMENTATION_STATUS.md`에 둔다.

## 루트

- `AGENTS.md`
  - Codex/Claude 작업 규칙과 Unity 작업 제한

- `CLAUDE.md`
  - Claude 작업용 보조 규칙

- `Futsal Brawl Game Design Document.docx`
  - 게임 디자인 문서

- `IMPLEMENTATION_STATUS.md`
  - 현재 구현 상태와 검증 기록

- `PROJECT_STRUCTURE.md`
  - 현재 프로젝트 배치 기준

- `Packages/`
  - Unity 패키지 선언과 lock 파일

- `ProjectSettings/`
  - Unity 프로젝트 설정

## Assets 구조

```text
Assets/
  _Game/
    Scripts/
      Runtime/
      Tests/
    Scenes/
    Prefabs/
    Materials/
    Audio/
    Animation/
    Effects/
    Settings/
  Dev/
  ThirdParty/
  TutorialInfo/
  DefaultNetworkPrefabs.asset
```

## `Assets/_Game`

실제 Futsal Brawl 게임 코드와 게임 소유 에셋을 둔다.

- `Scripts/Runtime/`
  - 빌드에 포함되는 게임 실행 코드

- `Scripts/Tests/EditMode/`
  - 순수 계산, 정책, 작은 adapter 검증

- `Scripts/Tests/PlayMode/`
  - 씬, 물리, 프리팹 연결 검증용 테스트

- `Scenes/`
  - 직접 관리하는 게임 씬

- `Prefabs/`
  - 직접 관리하는 게임 프리팹

- `Materials/`, `Audio/`, `Animation/`, `Effects/`, `Settings/`
  - 게임 전용 리소스

## Runtime 폴더

- `Match/`
  - 경기 상태, 점수, 시간, 득점, 리셋
  - 네트워크 경계: 이 폴더는 `ExperimentalNet` 타입을 참조하지 않는다. 경기 흐름 권한은 `IMatchNetwork`(`NetworkMatchState`), 선수 킥오프 리셋 지시는 `IKickoffResetRelay`(`NetworkPlayerAgent`)로 받는다.
  - 리셋 규칙: 경기 리셋 때 지워야 할 상태를 가진 컴포넌트는 `IMatchResettable`을 구현한다. `GameManager`는 `MatchReset.Apply`로 선수 오브젝트를 통째로 리셋하며 각 시스템 타입을 알지 않는다.
  - 위치 리셋: 선수·공을 시작 위치로 되돌리는 일과 리셋 대상 목록은 `KickoffResetter`가 맡고, `GameManager`는 경기 흐름(언제 리셋할지)만 정한다.

- `Characters/`
  - 캐릭터 이동, 상태, 애니메이션 연동
  - 네트워크 경계: 이 폴더는 `ExperimentalNet` 타입을 참조하지 않는다. 온라인 권한은 `ICharacterStateNetwork` 주입으로 받고(`NetworkCharacterStateLink`), 원격 모션은 `CharacterActionPose`로 재생한다.

- `Ball/`
  - 공 소유, 드리블, 슛/패스, 공 충돌 처리
  - 네트워크 경계: 이 폴더는 `ExperimentalNet` 타입을 참조하지 않는다. 공 권한은 `IBallNetwork`(`NetworkBall`), 선수 공 동작 경로는 `IPlayerBallNetwork`(`NetworkPlayerBallLink`) 주입으로 받는다.
  - 현재 책임 경계
    - `BallConfig`: 소유, 드리블, 슛, 물리 튜닝 데이터
    - `BallController`: 실제 현재 소유자, Rigidbody/Collider 상태, 소유 해제와 자유 공 물리의 단일 권한
    - `BallPossessionController`: 플레이어별 초기 획득, 사거리 내 재획득, 재획득 지연, 해제 시각, 소유 정리 규칙
    - `PlayerBallHandler`: 기존 AI, Input, Combat, UI, Match 호출자를 위한 호환 facade. 현재는 소유 위임과 함께 차징, 슛, 드리블 위치, 연출도 담당한다.
    - `PlayerBallNetworkRelay`: `PlayerBallHandler`의 온라인 중계(동작 전송, 스프린트 변화 감지, 원격 스프린트 상태, 킥 방송, 원격 속도). 네트워크 예외를 여기서 흡수한다.
  - 목표 구조 (필요성이 확인될 때만 다음 작업으로 진행)
    - `BallInteractionController`: 차징, 슛/패스 힘 계산, 드리블 위치, 슛 연출을 `PlayerBallHandler`에서 분리한다.
    - `PlayerBallHandler`: `CurrentOwner`, `HasBall`, `Shoot`, `ForceRelease`, `ClearPossession`, `IsCharging`, `ChargeAmount01` API를 유지하며 possession/interaction 내부로 위임한다.
    - 캐릭터 상태 계층은 이동/기절 등 행동 권한을 제공하고, Ball 코드는 권한을 판단해 소유·상호작용을 허용하거나 취소한다.
    - Combat은 피격 대상 판정 후 facade에 공 해제를 요청할 뿐, `BallController`의 Rigidbody·Collider·소유 상태를 직접 변경하지 않는다.

  - Implementation update: `BallInteractionController` owns the sprint-touch timer plus one active `Pass` or `Shot` charge, its force calculation, and cancellation. It receives the release-time camera direction instead of retaining a charge-start direction. `PlayerBallHandler` remains the compatibility facade and Unity presentation boundary.

- `Combat/`
  - 펀치, 태클, 히트 판정, 스턴, 넉백, 쿨다운
  - 권한 경계: `ICombatAuthority`는 내가 시작하는 전투 동작의 판정 경로와 연출 책임을 맡는다. `CombatRoutePolicy`는 경로를 고르는 순수 규칙이고, `OfflineCombatAuthority`는 기본 구현이다. `Combat/` 코드는 RPC나 P2P를 직접 호출하지 않는다.
  - 네트워크 구현인 `NetworkCombatAuthority`는 `ExperimentalNet/Combat/`에 두고, `NetworkPlayerAgent`가 스폰 시 주입한다.
  - 다른 플레이어에게서 온 전투 메시지(직접 P2P 수신, 확정 피격, AI 접촉)는 `ExperimentalNet/Combat/NetworkCombatReceiver`가 처리한다. `Combat/` 폴더는 `ExperimentalNet` 타입을 참조하지 않는다.
  - 대상 찾기: `CombatTargeting`이 사거리 안 가장 가까운 상대 찾기와 조준 보정의 단일 출처다. 물리 조회는 공용 NonAlloc 버퍼를 쓴다.
  - 피격 규칙: `CombatHitRules`가 동작별 피격 프로필, 막기 → 회피 판정, 피격 방향 계산의 단일 출처다. 오프라인과 직접 P2P는 적용 단계만 각자 처리한다.
  - `CombatActionKind`는 모든 경로(NGO RPC, 직접 P2P 패킷)가 직렬화하는 유일한 동작 enum이다. 값은 맨 뒤에만 추가한다.

- `Input/`
  - 사람 플레이어 입력 처리
  - `GameplayInputReader`는 `Settings/InputSystem_Actions.inputactions`의 기본 키 바인딩을 의미 단위 입력과 pressed/held/released 상태로 변환한다.
  - `PlayerInput`, `GameManager`, `CameraViewSwitcher`, `ViewHintUI`는 키코드가 아닌 `GameplayInputAction`만 읽는다. 추후 재지정과 저장은 Input 폴더의 override/persistence 서비스로 추가한다.
  - `ContextualPlayerActionRouter`는 공 소유 상태에 따라 의미 입력을 게임 행동으로 선택한다. `PlayerInput`은 이동·질주 입력과 라우터 호출만 유지한다.
  - Alt 원터치 준비의 상태와 실행은 Ball 도메인의 `OneTouchIntentBuffer`와 `OneTouchActionExecutor`가 담당한다.

- `Camera/`
  - Futsal 전용 카메라 정책과 Cinemachine backend adapter
  - 루트에는 `ThirdPersonActionCamera`, 설정, MonoBehaviour adapter를 둔다.
  - `Core/`
    - 카메라 context, director, mode 결과, 최종 plan처럼 모드 공통 데이터를 둔다.
  - `Modes/`
    - 기본 3인칭과 이후 추가되는 possession 등 프레이밍 정책을 둔다.
  - `Resolvers/`
    - aim, position/collision, FOV, effect처럼 값 종류별 계산을 둔다.
  - `Backends/`
    - Unity Camera와 Cinemachine에 최종 plan을 적용하는 구현을 둔다.

- `AI/`
  - 간단 AI 판단과 행동 선택

- `UI/`
  - HUD, 경기 표시, 게이지, 쿨다운, 안내 표시

- `Audio/`
  - 오디오 재생 라우팅

- `VFX/`
  - 파티클 수명, 골망, 이펙트 보조 로직

- `ExperimentalNet/`
  - 확정 전 Netcode/LAN 실험 코드
  - `LobbyController`(NetworkBehaviour)는 방 수명주기와 NetworkList 동기화만 맡고, 판단 규칙은 순수 클래스에 둔다: 경기 시작 조건 `LobbyStartGate`, 팀 배치 `LobbyTeamJoinPolicy`, 직접 P2P 참가자·준비 목록 `DirectP2p/P2pParticipantRoster`, 준비 보고 검증 `DirectP2p/P2pMatchStartGate`.

## 외부/보조 폴더

- `Assets/Dev/`
  - 임시 실험, 캡처, 테스트용 보조 자료

- `Assets/ThirdParty/`
  - 직접 작성하지 않은 외부 에셋이나 플러그인 자료

- `Assets/TutorialInfo/`
  - Unity 템플릿/튜토리얼 안내 자료

- `Assets/DefaultNetworkPrefabs.asset`
  - Unity/Netcode가 루트에 유지하는 기본 네트워크 프리팹 목록

## 배치 원칙

- Runtime 코드와 Editor 코드는 분리한다.
- Editor 전용 코드는 `Assets/_Game/Scripts/Editor/`에 둔다.
- `.unity`, `.prefab`, `.asset`, `.inputactions`는 직접 YAML 편집하지 않는다.
- Scene/Prefab/Asset 변경은 Unity Editor, Unity MCP, 또는 반복 가능한 Editor Tool로 수행한다.
- `Library/`, `Temp/`, `Logs/`, `obj/`, `UserSettings/`는 관리 대상에서 제외한다.
- 기능 구현 중 대규모 구조 이동은 피하고, 구조 정리는 별도 작업으로 분리한다.
- `ExperimentalNet/` 코드는 승인 전 온라인 기능 확장 없이 실험/정리 대상으로만 다룬다.

## 2026-07-22 Camera Look boundary

- `Assets/_Game/Scripts/Runtime/Input/MouseLookInput.cs`
  - 마우스 delta와 커서 잠금 상태만 담당한다.
- `Assets/_Game/Scripts/Runtime/Camera/Look/`
  - `CameraLookController`는 수동 yaw/pitch, 감도, Y축 반전, pitch 제한만 담당한다.
  - `CameraLookState`는 입력을 읽지 않고 해석된 yaw/pitch만 카메라 코드에 전달한다.
- `Camera/Core/`와 `Camera/Modes/`
  - 3인칭/공 소유 프레이밍만 선택하며, 카메라 heading이나 ball-assist yaw를 결정하지 않는다.
- `Camera/Resolvers/PositionResolver`
  - 수동 yaw로 카메라 뒤쪽 위치를 계산하고, pitch는 aim target offset으로 분리한다. 충돌 거리 보정도 유지한다.
- `Camera/CinemachineActionCameraBackend`
  - follow rig에는 yaw만 적용하며, `CinemachineThirdPersonFollow`에는 framing 거리/높이, `CinemachineHardLookAt`에는 pitch aim offset을 전달한다.
