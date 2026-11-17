# 피격 판정 규칙 통합 (Combat Hit Rules) RFC

작성: 2026-11-17
상태: 구현 완료 (EditMode 253/253)
선행 작업: `2026-11-17-combat-authority-boundary-design.md` (격투 권한 경계 1단계)
담당 이슈: #4 전투 / 태클 / 피격

## 1. 문제

피격을 판정하는 곳이 두 군데이고, 같은 규칙을 각자 반복한다.

- 오프라인/호스트: `CombatController.Hit()` — 공격자가 피격자에게 적용한다.
- 직접 P2P: `CombatController.ResolveP2pInteraction()` — 피격자가 자기 자신에게 적용한다.

| 중복된 규칙 | 현재 위치 |
|---|---|
| 동작별 수치(넉백, 스턴, 공 해제, 공 넉백) | 오프라인 호출부 3곳에 인라인, `GetP2pHitValues` |
| 동작별 파워 게이지 보상 | 오프라인 호출부, `ResolveAiContact`, `PlayP2pResultPresentation` |
| 막기 → 회피 → 적중 순서 | `Hit()`, `ResolveP2pInteraction`, `TryApplyPowerStunHere` |
| 피격 방향·위치 계산 | `Hit()`, `ApplyP2pHit`, `PlayP2pResultPresentation` |
| 파워스턴 예외(0.7초, 막기 불가, 보상 없음) | 오프라인, P2P, 미러링 경로에 각각 |

또 동작 종류 enum이 두 개다.
- `CombatActionKind`: NGO RPC용. Punch 0, SlideTackle 1, CrossPunch 2, PowerStun 3.
- `P2pCombatActionKind`: P2P 패킷용. Punch 1, SlideTackle 2, CrossPunch 3, Grab 4, PowerStun 5.

변환 함수도 두 곳(`CombatController.ToCombatActionKind`, `NetworkCombatAuthority.ToP2pKind`)에 있다. 스킬이 늘어날 때마다 enum 두 개와 변환을 함께 고쳐야 하고, 하나를 빠뜨리면 P2P에서만 고장 난다.

## 2. 결정 사항

| 질문 | 결정 |
|---|---|
| 공통 모듈 범위 | **규칙 + 판정 공유**: 동작별 프로필, 막기 → 회피 판정, 피격 방향 계산을 한 곳에 둔다. 마지막 '적용' 단계(`ApplyHit` / `ApplyDirectP2pHit`, 연출·보상 경로)는 경로별로 남긴다. |
| enum | **하나로 합친다.** `CombatActionKind`에 `Grab = 4`를 맨 뒤에 추가하고, `P2pCombatActionKind`를 없앤다. P2P 패킷도 같은 값을 쓴다. 값은 맨 뒤에만 추가하고, 순서를 바꾸거나 지우지 않는다. |
| 수치 출처 | **기존 `CombatConfig`를 읽는다.** 파워스턴 0.7초와 게이지 보상 매핑은 규칙 파일의 상수로 모은다. `.asset` 변경은 없다. |
| 동작 변화 | **없음(순수 리팩터링).** 두 흐름의 작은 차이(같은 위치일 때 방향 폴백, P2P 타겟 탐색의 사거리 보정)는 그대로 두고, 차이는 규칙 함수의 인자로 표현한다. |
| 작업 순서 | **enum 먼저, 규칙 나중.** 단계마다 테스트하고 따로 커밋한다. |

## 3. 제안 인터페이스

```csharp
// Combat/CombatActionKind.cs — 네트워크 직렬화 값. 맨 뒤에만 추가한다.
public enum CombatActionKind : byte
{
    Punch = 0,
    SlideTackle = 1,
    CrossPunch = 2,
    PowerStun = 3,
    Grab = 4,
}

// Combat/CombatHitRules.cs
public enum CombatDefenseKind { Unblockable, Attack, Tackle }
public enum CombatHitOutcome { Hit, Blocked, Evaded }

public readonly struct CombatHitProfile
{
    public CombatActionKind Kind { get; }
    public float KnockbackForce { get; }
    public float StunDuration { get; }
    public bool ReleasesBall { get; }
    public float BallKnockbackForce { get; }
    public CombatDefenseKind Defense { get; }
    public bool AwardsPower { get; }
    public PowerGaugeGainSource GainSource { get; }
}

public static class CombatHitRules
{
    public const float PowerStunDuration = 0.7f;

    // Grab은 피격 프로필이 없다(false).
    public static bool TryGetProfile(CombatConfig config, CombatActionKind kind, out CombatHitProfile profile);

    // 막기(피격자의 방어 창 소비) → 무적 회피(NotifyEvaded) 순서로 판정한다.
    public static CombatHitOutcome CheckDefense(
        in CombatHitProfile profile, CharacterState victim, DefenseController defense, Vector3 attackerPosition);

    // 수평 방향과 이펙트 위치(피격자 + up - dir * 0.3). 같은 위치면 fallback을 쓴다.
    public static void GetHitGeometry(
        Vector3 victimPosition, Vector3 attackerPosition, Vector3 fallbackDirection,
        out Vector3 direction, out Vector3 hitPosition);
}
```

## 4. 이전 계획

### 1단계: enum 통합 (커밋 1)

1. `CombatActionKind`에 `Grab = 4`를 추가하고 각 값에 명시적 숫자를 붙인다.
2. `P2pCombatActionKind` 사용처(`P2pCombatProtocol`, `DirectP2pCombatSync`, `P2pPresentationDispatcher`, `NetworkPlayerAgent`, `NetworkCombatAuthority`, `CombatController`, 테스트)를 `CombatActionKind`로 바꾼다.
3. `ToCombatActionKind`, `ToP2pKind` 변환을 지운다.
4. `P2pCombatProtocol.IsKnown`을 `Punch..Grab` 범위로 바꾼다. 패킷 바이트 값이 바뀌므로 패킷 `Version`을 2로 올려, 예전 빌드의 패킷을 잘못 해석하지 않고 거부하게 한다.
5. 각 enum 값의 숫자를 고정하는 테스트를 추가한다.

### 2단계: 피격 규칙 (커밋 2)

1. `CombatHitRulesTests`로 TDD: 프로필 → 막기/회피 판정 → 방향 계산.
2. 오프라인 호출부(`Punch`, `CrossPunch`, `SlideTackle`, `ResolveAiContact`)가 `TryGetProfile` + `Hit(victim, profile)`을 쓰게 한다.
3. `Hit()`, `TryApplyPowerStunHere`, `ResolveP2pInteraction`이 `CheckDefense`와 `GetHitGeometry`를 쓰게 한다.
4. `GetP2pHitValues`, `MirrorConfirmedHitStun`, `ApplyConfirmedBallHit`, `PlayP2pResultPresentation`의 수치·보상 계산을 프로필로 바꾸고 `GetP2pHitValues`를 지운다.

## 5. 범위 밖

- 타겟 탐색(`TryFindP2pInteractionTarget`의 사거리 보정, 오프라인 OverlapSphere)
- 직접 P2P 접촉 지연·수명 표(`NetworkCombatAuthority.GetContactDelay`)
- 잡기 판정, P2P 수신 쪽 구조, AI 접촉 권한 (권한 경계 2단계)
- `CharacterState`의 네트워크 분기
- 스킬을 데이터 에셋으로 정의하는 구조(`CombatActionId` 통합 포함). 스킬이 늘어나면 별도 작업으로 다룬다.

후속 후보로 남기는 동작 차이:
- 같은 위치에서의 방향 폴백: 오프라인은 공격자 정면, P2P는 피격자 정면을 쓴다.
- P2P 결과 연출은 `actionDirection`을 폴백으로 쓴다.

## 6. 트레이드오프

- 장점
  - 수치·보상·막기 규칙을 한 곳에서 고친다.
  - 새 스킬은 enum 값 1개와 프로필 1줄로 시작한다.
  - 규칙을 Unity 씬 없이 테스트할 수 있다.
- 비용
  - P2P 패킷 값이 바뀌어 새 빌드끼리만 호환된다. 남은 수동 테스트에 어차피 새 빌드가 필요하다.
  - 1단계에서 `ExperimentalNet` 파일 여러 개가 함께 바뀐다.
  - `CheckDefense`는 피격자의 방어 창을 소비하고 회피 알림을 보내는 부수효과가 있다. 순수 함수가 아니므로 테스트는 실제 컴포넌트로 한다.

## 7. 테스트 계획

- 신규 `CombatHitRulesTests`
  - 동작별 프로필 값이 `CombatConfig`와 일치한다(펀치, 크로스펀치, 태클, 파워스턴).
  - Grab은 프로필이 없다.
  - 막기 가능한 동작은 방어 중인 피격자에게 Blocked, 파워스턴은 막기를 무시한다.
  - 무적 피격자는 Evaded이고 회피 알림을 받는다.
  - 방향 계산과 같은 위치일 때의 폴백.
- 신규 enum 값 고정 테스트.
- 기존 통합 테스트(`CombatControllerAuthorityTests`, `DefenseCombatIntegrationTests`, `PowerGaugeIntegrationTests`, `DirectP2pCombatSyncTests`, `P2pCombatProtocolTests`, `P2pPresentationDispatcherTests`)가 동작 불변을 확인한다.
- 전체 EditMode 실행.
- 수동 확인(새 Windows 빌드 필요): 직접 P2P 1v1에서 펀치, 크로스펀치, 태클, 파워스턴, 잡기, 막기, 회피.
