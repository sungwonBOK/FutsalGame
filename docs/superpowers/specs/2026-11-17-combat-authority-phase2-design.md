# 격투 권한 경계 2단계 (Combat Authority Phase 2) RFC

작성: 2026-11-17
상태: 구현 완료 (EditMode 269/269)
선행 작업: `2026-11-17-combat-authority-boundary-design.md`, `2026-11-17-combat-hit-rules-design.md`
담당 이슈: #4 전투 / 태클 / 피격

## 1. 문제

1단계 뒤에도 `CombatController`(833줄)는 `Combat/` 폴더에서 유일하게 네트워크 코드를 직접 안다.

| 그룹 | 메서드 | 호출하는 쪽 |
|---|---|---|
| A. 직접 P2P 수신 | `ResolveP2pInteraction`, `ResolveP2pGrab`, `PlayP2pResultPresentation`, `PlayP2pPresentation`, `CancelP2pPresentation`, `BeginP2pGrabWithRemote`, `ReleaseP2pGrabWithRemote`, `FindRemoteHumanCombatant` | `DirectP2pCombatSync`, `P2pPresentationDispatcher` |
| B. 확정·AI 접촉 | `MirrorConfirmedHitStun`, `ApplyConfirmedBallHit`, `IsPlausibleContact`, `ResolveAiContact`, `TryFindP2pInteractionTarget` | `NetworkPlayerAgent`, `DirectP2pCombatSync`, `NetworkCombatAuthority` |
| C. 잡기 송신 | `TryGrab`(직접 P2P 시작), `TryCancelGrab`(`SendGrabReleased`), `TryEscapeGrab`(P2P 중 탈출 막기) | 입력 라우터 |
| D. 잔여 | `netAgent`, `IsNetworked`, `HasHitAuthority`, `DirectP2p` | 내부 |

`PlayP2pRemoteActionPresentation`은 호출하는 곳이 없다.

## 2. 결정 사항

| 질문 | 결정 |
|---|---|
| 수신 쪽 위치 | `ExperimentalNet/Combat/NetworkCombatReceiver` **일반 C# 클래스**. `NetworkPlayerAgent`가 소유하고, P2P 동기화·연출·RPC 코드는 이 클래스를 호출한다. 프리팹 변경 없음. |
| 잡기 송신 | **이번에 포함.** `TryGrab`도 `Authority.Submit(Grab)`을 거친다. `ICombatAuthority`에 잡기 취소 알림과 탈출 허용 여부 두 멤버만 추가한다. |
| CombatController 공개 면 | **최소한으로.** ① `Config` 읽기 ② `ApplyHitToSelf` ③ `TryResolveConfirmedContact`. AI 접촉 쿨다운은 `CombatController`에 남아 경기 리셋 때 같이 초기화된다. 네트워크 검사(권한, 경기 중 여부, 타겟 재확인)는 수신 클래스가 한다. |
| 동작 변화 | 없음(순수 리팩터링). |

목표: 끝나면 `Combat/` 폴더의 어떤 파일도 `ExperimentalNet` 타입을 참조하지 않는다.

## 3. 제안 인터페이스

```csharp
// Combat/ICombatAuthority.cs — 추가 멤버
public interface ICombatAuthority
{
    // 기존: Submit, CanResolveHits, PublishHit, AwardPower

    /// <summary>잡기를 이 프로세스에서 풀어도 되는지. 직접 P2P 중이면 상대가 풀어야 하므로 false.</summary>
    bool AllowsLocalGrabEscape { get; }

    /// <summary>내가 잡기를 취소했음을 알린다(직접 P2P면 상대에게 해제 메시지 전송).</summary>
    void NotifyGrabCancelled();
}

// Combat/CombatController.cs — 네트워크를 모르는 공개 메서드
public CombatConfig Config { get; }
public void ApplyHitToSelf(Vector3 attackerOrigin, in CombatHitProfile profile);      // 연출 + ApplyDirectP2pHit
public bool TryResolveConfirmedContact(CharacterState target, CombatActionKind kind); // 상태 검사 + 쿨다운 + Hit
public void PlaySlideDustLocal();                                                     // P2P 태클 연출용

// Combat/CombatHitRules.cs — 공 넉백 공식을 규칙으로 옮긴다
public static Vector3 GetBallReleaseImpulse(Vector3 direction, float force);

// ExperimentalNet/Combat/NetworkCombatReceiver.cs
public sealed class NetworkCombatReceiver
{
    public NetworkCombatReceiver(NetworkPlayerAgent agent, CombatController combat);

    public bool TryFindInteractionTarget(CombatActionKind kind, Vector3 direction, out CharacterState target);
    public P2pCombatResolution ResolveInteraction(CombatActionKind kind, Vector3 attackerOrigin, ulong attackerClientId);
    public void PlayResultPresentation(CombatActionKind kind, P2pCombatResolution resolution, Vector3 attackerOrigin, Vector3 actionDirection);
    public void PlayPresentation(P2pPresentationAction action, P2pPresentationProfile profile, Vector3 attackerOrigin);
    public void CancelPresentation(P2pPresentationCancelStyle cancelStyle);
    public void BeginGrabWithRemote();
    public void ReleaseGrabWithRemote();
    public void MirrorConfirmedHitStun(CombatActionKind kind);
    public void ApplyConfirmedBallHit(CombatActionKind kind, Vector3 attackerOrigin, uint possessionRevision);
    public bool IsPlausibleContact(CombatActionKind kind, Vector3 attackerOrigin, Vector3 targetPosition);
    public void ResolveAiContact(CharacterState target, CombatActionKind kind, Vector3 direction);
}
```

잡기 경로:
- `OfflineCombatAuthority`
  - `Submit(Grab)` → `ResolveHere`. 동작 연출은 `GrabController`가 하므로 재생하지 않는다.
  - `AllowsLocalGrabEscape` → true. `NotifyGrabCancelled` → 아무것도 하지 않는다.
- `NetworkCombatAuthority`
  - `Submit(Grab)`: 직접 P2P 준비됐고 시작에 성공하면 `HandledElsewhere`, 아니면 `ResolveHere`. 지금처럼 NGO RPC와 방송은 하지 않는다.
  - `AllowsLocalGrabEscape` → 직접 P2P 준비 안 됨.
  - `NotifyGrabCancelled` → 진행 중인 로컬 잡기가 있으면 `SendGrabReleased`.

## 4. 이전 계획

1. `ICombatAuthority` 확장, 오프라인·네트워크 구현, `TryGrab`·`TryCancelGrab`·`TryEscapeGrab` 이전 (TDD: `CombatControllerAuthorityTests`).
2. `ApplyHitToSelf`, `TryResolveConfirmedContact`, `Config` 공개, `GetBallReleaseImpulse` (TDD).
3. `NetworkCombatReceiver` 생성. A·B 그룹 메서드를 옮기고 `DirectP2pCombatSync`, `P2pPresentationDispatcher`, `NetworkPlayerAgent`, `NetworkCombatAuthority` 호출을 바꾼다.
4. `CombatController`에서 `netAgent`, `IsNetworked`, `HasHitAuthority`, `DirectP2p`, 죽은 코드를 지운다. `Combat/`에 `ExperimentalNet` 참조가 없는지 확인한다.

## 5. 범위 밖

- `CharacterState`, `CharacterAnimator`, `Ball/`의 네트워크 참조(다른 시스템)
- 접촉 지연 표, 타겟 탐색 보정 값, AI 접촉의 호스트 왕복 지연 개선(지연 최적화 후보)
- `GrabController` 내부 구조

## 6. 트레이드오프

- 장점
  - `Combat/` 폴더가 네트워크를 몰라서, 오프라인 규칙을 Unity 씬만으로 테스트할 수 있다.
  - 수신 쪽 지연 개선은 `NetworkCombatReceiver` 하나만 고치면 된다.
- 비용
  - `CombatController`에 공개 메서드 4개가 늘어난다.
  - `NetworkCombatReceiver`는 NGO 스폰이 필요한 부분이 많아 자동 테스트가 제한된다.
  - 호출하는 쪽 파일 4개가 함께 바뀐다.

## 7. 테스트 계획

- `CombatControllerAuthorityTests`에 추가
  - 잡기를 권한에 제출한다. HandledElsewhere면 로컬 잡기를 시작하지 않는다.
  - 잡기 취소를 권한에 알린다.
  - 권한이 탈출을 막으면 잡힌 선수가 빠져나오지 못한다.
- 신규 테스트
  - `ApplyHitToSelf`가 스턴과 넉백을 자신에게 적용한다.
  - `TryResolveConfirmedContact`가 대상에 피격을 적용한다. 쿨다운 안의 두 번째 접촉은 무시하고, 경기 리셋 후에는 다시 허용한다. 기절한 공격자는 무시한다.
  - `OfflineCombatAuthority`는 잡기에 동작 연출을 재생하지 않는다.
  - `GetBallReleaseImpulse` 공식.
- 기존 `PlayerBallPossessionTests`의 확정 공 해제 테스트는 `NetworkCombatReceiver`를 통해 같은 동작을 확인한다.
- 전체 EditMode 실행.
- 수동 확인(새 Windows 빌드): 직접 P2P 1v1 잡기·탈출·잡기 취소, 사람 → AI 펀치·태클, 피격 연출.
