# 격투 권한 경계 (Combat Authority Boundary) RFC

작성: 2026-11-17
상태: 설계 합의 완료, 구현 전
범위: `Combat/CombatController`의 **송신 쪽(내가 동작을 시작할 때)** 권한 분기만 다룬다. 공(`PlayerBallHandler`, `BallController`)과 캐릭터 상태(`CharacterState`)는 이번 범위가 아니다.

## 1. 문제

`CombatController`(1,028줄)의 동작 메서드 `Punch`, `CrossPunch`, `SlideTackle`, `TryPowerStun`이 모두 같은 네트워크 분기를 직접 반복한다.

```
쿨다운 확인
→ 직접 P2P 준비됨?      → DirectP2pCombatSync.TryBeginLocalAction, return
→ 내 화면 연출?          (PlaysPresentationLocally)
→ 게스트 소유자?         → netAgent.RequestCombatActionRpc, return
→ 온라인이면 연출 방송    (netAgent.BroadcastCombatAnimation)
→ 판정 권한 없음?        → return
→ 로컬 판정 (OverlapSphere → Hit)
```

`Hit()` 안에서도 두 군데가 다시 갈린다.
- 피격 연출: 방송할지, 로컬에서 재생할지
- 파워 게이지 지급: RPC로 보낼지, 직접 줄지

이 분기를 판단하는 속성도 여러 개다: `IsNetworked`, `ForwardsToServer`, `HasHitAuthority`, `PlaysPresentationLocally`, `IsDirectP2pActive`. 그래서 다음과 같은 문제가 생긴다.
- 새 기술을 추가할 때마다 세 가지 경로를 모두 손으로 맞춰야 한다.
- 경로 선택 규칙을 Unity 없이 테스트할 수 없다.
- `Combat/` 폴더가 `ExperimentalNet`의 `NetworkPlayerAgent`, `DirectP2pCombatSync`, `P2pCombatActionKind`를 직접 안다.

## 2. 결정 사항

| 질문 | 결정 |
|---|---|
| 범위 | 격투만 먼저 한다. 공과 캐릭터 상태는 같은 틀로 이후 별도 작업에서 다룬다. |
| 모듈 형태 | **실행형**: 권한 모듈이 경로를 고르는 것뿐 아니라 실제 전송, 연출 방송, 게이지 지급까지 맡는다. |
| 경로 선택 시점 | **매 동작마다 다시 고른다.** P2P가 경기 도중 열릴 수 있으므로, 고르는 규칙을 순수 함수로 두고 호출할 때마다 평가한다. |
| 배치와 연결 | 인터페이스, 오프라인 구현, 경로 규칙은 `Combat/`에 둔다. 네트워크 구현은 `ExperimentalNet/`에 **일반 C# 클래스**로 두고, `NetworkPlayerAgent`가 스폰 시 주입한다. 프리팹과 씬은 바꾸지 않는다. |
| 작업 트리 | 커밋하지 않은 P2P 재작성 변경 위에서 바로 작업한다(사용자 결정). |

## 3. 제안 인터페이스

### 3.1 경로 규칙 (순수, `Combat/CombatRoutePolicy.cs`)

```csharp
public enum CombatRoute { ResolveHere, ForwardToHost, DirectPeer }

public readonly struct CombatRouteInputs
{
    public readonly bool Networked;        // netAgent != null && IsSpawned
    public readonly bool IsOwner;
    public readonly bool IsServer;
    public readonly bool DirectPeerReady;  // DirectP2pCombatSync.IsReady
}

public static class CombatRoutePolicy
{
    public static CombatRoute Select(in CombatRouteInputs s);
    public static bool PlaysActionPresentationLocally(in CombatRouteInputs s); // !Networked || IsOwner
    public static bool BroadcastsActionPresentation(in CombatRouteInputs s);   // Networked && route == ResolveHere
    public static bool CanResolveHits(in CombatRouteInputs s);                 // (!Networked || IsServer) && !DirectPeerReady
}
```

현재 코드를 그대로 옮긴 경로 표:

| 상황 | Networked | IsOwner | IsServer | DirectPeerReady | 경로 |
|---|---|---|---|---|---|
| 오프라인 | F | – | – | – | ResolveHere |
| 직접 P2P 준비됨 (호스트·게스트 무관) | T | T | – | T | DirectPeer |
| 게스트 본인, P2P 없음 | T | T | F | F | ForwardToHost |
| 호스트 본인, P2P 없음 | T | T | T | F | ResolveHere (+방송) |
| 호스트가 게스트 요청을 대신 실행 | T | F | T | F | ResolveHere (+방송, 로컬 연출 없음) |

> 지금 코드에서는 P2P 확인(`TryBeginDirectP2pAction`)이 소유자·서버 확인보다 **먼저** 실행된다. 표도 이 순서를 그대로 따른다. `DirectP2pCombatSync.IsReady`는 내부에서 이미 "로컬 사람 선수인지"를 확인하므로 위 표와 맞다.

### 3.2 실행 인터페이스 (`Combat/ICombatAuthority.cs`)

```csharp
public enum CombatSubmitResult { ResolveHere, HandledElsewhere, Rejected }

public interface ICombatAuthority
{
    // 경로를 고르고, ResolveHere가 아니면 전송까지 끝낸다.
    // 로컬 동작 연출(모션·먼지)도 여기서 결정해 presenter에 맡긴다.
    CombatSubmitResult Submit(CombatActionKind kind, Vector3 lockedDirection, Vector3 rawDirection);

    bool CanResolveHits { get; }                      // 슬라이드 FixedUpdate, AI 접촉 확인

    void PublishHit(CharacterState victim, Vector3 hitPosition, Vector3 hitDirection); // 방송 or 로컬 연출
    void AwardPower(PowerGaugeGainSource source);      // 원격 소유자에게 RPC or 직접 지급
}

public interface ICombatPresenter   // CombatController가 구현
{
    void PlayActionPresentationLocal(CombatActionKind kind);
    void PlayHitPresentationLocal(Vector3 hitPosition, Vector3 hitDirection, bool involvesLocalPlayer);
}
```

- `OfflineCombatAuthority` (`Combat/`)
  - `Submit`: 로컬 연출을 재생하고 `ResolveHere`를 반환한다.
  - `CanResolveHits`: 항상 `true`.
  - `PublishHit`: 로컬 연출을 재생한다.
  - `AwardPower`: `PowerGauge.TryAdd`를 호출한다.
- `NetworkCombatAuthority` (`ExperimentalNet/Combat/`)
  - 매 호출마다 `CombatRoutePolicy.Select`로 경로를 고른다.
  - `DirectP2pCombatSync.TryBeginLocalAction`, `RequestCombatActionRpc`, `BroadcastCombatAnimation`, `BroadcastHitPresentation`, `ServerAwardHitPower`를 호출한다.
  - `CombatActionKind`와 `P2pCombatActionKind`의 변환, P2P 접촉 지연·수명 값(`GetP2pInteractionDelay/Lifetime`)도 이 클래스로 옮긴다.

### 3.3 이동 후 CombatController 모습

```csharp
public void Punch(Vector3 actionDirection)
{
    if (!CanAct()) return;
    if (!TryConsumeCooldown(BasicPunch, out punch)) return;
    Vector3 locked = ResolveCombatDirection(actionDirection);
    if (Authority.Submit(CombatActionKind.Punch, locked, actionDirection) != CombatSubmitResult.ResolveHere)
        return;
    DetectAndHit(punch, locked);
}

private ICombatAuthority Authority => injectedAuthority ?? offlineAuthority;
public void SetAuthority(ICombatAuthority authority);   // null이면 오프라인으로 되돌린다
```

## 4. 이번 범위에서 하지 않는 것

- **받는 쪽 P2P 진입점**: `ResolveP2pInteraction`, `PlayP2p*`, `TryFindP2pInteractionTarget`, `ApplyConfirmedBallHit`, `MirrorConfirmedHitStun`, `IsPlausibleContact`, `ResolveAiContact`는 `CombatController`에 남긴다. 따라서 1단계가 끝나도 `CombatController`는 이 메서드들에서 `NetworkPlayerAgent`를 계속 참조한다. 이 메서드들은 2단계 별도 작업에서 `NetworkCombatAuthority` 또는 수신 어댑터로 옮긴다.
- **피격 규칙 통합**: `Hit()`와 `ResolveP2pInteraction`의 판정 중복, P2P 지연 값을 `CombatConfig`로 옮기는 일은 후보 2번 작업으로 남긴다.
- **`CharacterState.ApplyHit`의 네트워크 분기**: 캐릭터 상태 작업으로 남긴다.
- **기획 변경 없음**: 동작, 수치, 타이밍을 바꾸지 않는 순수 구조 변경이다.

## 5. 마이그레이션 단계

각 단계가 끝날 때마다 컴파일하고 EditMode 전체를 실행한다.

0. **기준점 저장**: 시작 전에 `CombatController.cs`, `NetworkPlayerAgent.cs`의 현재 diff를 scratchpad에 patch로 저장한다. 커밋하지 않은 P2P 변경 위에서 작업하므로, 리팩터링으로 바뀐 부분만 따로 볼 수 있게 하기 위함이다. GitHub 이슈에 시작 메모를 남긴다.
1. `CombatActionKind` enum을 `NetworkPlayerAgent.cs`에서 `Combat/CombatActionKind.cs`로 옮긴다. 이름과 byte 값은 유지해 RPC 직렬화가 그대로 동작하게 한다.
2. `CombatRoutePolicy`와 표 기반 테스트를 추가한다. 현재 동작을 그대로 기록하는 characterization 테스트다.
3. `ICombatAuthority`, `ICombatPresenter`, `OfflineCombatAuthority`를 추가한다. `CombatController`는 아직 기존 분기를 유지하고 `SetAuthority`만 추가한다.
4. `NetworkCombatAuthority`를 추가하고, `NetworkPlayerAgent.OnNetworkSpawn`/`OnNetworkDespawn`에서 주입하고 해제한다.
5. `Punch` → `CrossPunch` → `SlideTackle` → `TryPowerStun` 순서로 한 메서드씩 `Authority.Submit`으로 바꾼다.
6. `Hit()`의 연출·게이지 분기를 `PublishHit`/`AwardPower`로 바꾸고, `FixedUpdate`의 판정 조건을 `Authority.CanResolveHits`로 바꾼다.
7. 이제 쓰이지 않는 `ForwardsToServer`, `PlaysPresentationLocally`, `DirectP2p` 속성 등을 지운다. 단, 받는 쪽 메서드가 쓰는 것은 남긴다.
8. `IMPLEMENTATION_STATUS.md`, `PROJECT_STRUCTURE.md`를 갱신하고 이슈를 업데이트한다.

## 6. 테스트 계획

- **`CombatRoutePolicyTests`** (EditMode, 순수): 3.1의 표 한 줄마다 테스트 하나씩 작성하고, 연출·방송·`CanResolveHits` 조합도 확인한다.
- **`CombatControllerAuthorityTests`** (EditMode): `FakeCombatAuthority`를 주입해 다음을 확인한다.
  - `Submit`이 알맞은 kind와 방향으로 호출되는지
  - `HandledElsewhere`일 때 로컬 판정이 일어나지 않는지
  - 쿨다운이 Submit 전에 소비되는지 (현재 동작 유지)
  - 슬라이드에서 `CanResolveHits=false`면 FixedUpdate 판정이 꺼지는지
- **기존 테스트 유지**: `DefenseCombatIntegrationTests`, `PowerGaugeIntegrationTests`, `CombatBallConfigTests`, `DirectP2pCombatSyncTests`가 모두 통과해야 한다.
- **수동 확인** (자동 테스트로 대신할 수 없음):
  1. 오프라인 Play Mode: 펀치, 크로스, 태클, 파워스턴의 모션·피격·게이지
  2. 사람 1 + AI 3 (P2P 링크 없음): 게스트 → 호스트 경로
  3. Host+Guest 1대1, `gameplay-v1` 열림: 직접 P2P 경로, 방어·회피
  4. 호스트 선수가 AI를 공격: 호스트 판정과 방송 연출이 한 번씩만 나오는지

## 7. 트레이드오프와 위험

- **이점**
  - 송신 쪽 네트워크 분기가 `NetworkCombatAuthority` 한 곳에 모인다.
  - 경로 규칙을 표로 테스트할 수 있다.
  - 이후 공·캐릭터 상태 작업이 같은 틀을 재사용할 수 있다.
- **비용**: 파일 4~5개가 늘어난다. 1단계만으로는 `Combat/`의 `ExperimentalNet` 의존이 완전히 사라지지 않는다(4절 참고).
- **위험**
  - 연출이 두 번 나오거나 아예 빠질 수 있다. 특히 "호스트가 대신 실행" 경로가 그렇다.
  - 커밋하지 않은 변경과 diff가 섞인다. 0단계의 기준 patch로 완화한다.
  - 2클라이언트 수동 확인 전까지는 온라인 동작이 같다고 보장할 수 없다.
