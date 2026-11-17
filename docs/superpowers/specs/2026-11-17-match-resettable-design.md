# 경기 리셋 인터페이스 (IMatchResettable) RFC

작성: 2026-11-17
상태: 구현 완료 (EditMode 303/303)
담당 이슈: #5 경기 흐름 / 리셋

## 1. 문제

킥오프와 득점 뒤 리셋은 `GameManager`가 캐릭터의 시스템을 하나하나 알고 직접 부른다.

```csharp
// GameManager.ClearCharacterState
CharacterState.ResetState();
CharacterLocomotion.ResetMobilityState();
PlayerInput.ClearPreparedActions();
PlayerBallHandler.ResetBallInput();
CombatController.ResetCombatState();
// NewMatchRoutine → ResetPowerGauges(): 씬 전체 FindObjectsByType<PowerActivationController>, <PowerGauge>
```

- 상태를 가진 시스템을 새로 만들 때마다 `GameManager`를 고쳐야 하고, 빠뜨리면 이전 킥오프의 상태가 남는다.
- 한 시스템의 리셋에서 예외가 나면 그 뒤 시스템들은 리셋되지 않는다.
- **실제 버그**: 온라인 경기의 리셋 흐름은 호스트에서만 돈다. 게스트가 소유한 선수는 소유자 쪽에서 `TeleportRpc`가 공 입력만 지운다. 그래서 게스트 화면의 스태미나, 회피·전투 쿨다운, 잡기, 직접 P2P 스턴, 준비된 입력이 킥오프 뒤에도 남는다. 이동과 직접 P2P 전투는 소유자 쪽 상태로 돌기 때문에, 게스트만 스태미나가 빈 채로 킥오프를 시작할 수 있다.

## 2. 결정 사항

| 질문 | 결정 |
|---|---|
| 형태 | `Match/IMatchResettable` 인터페이스 하나: `ResetForMatch(MatchResetScope scope)`. 범위는 `Kickoff`(킥오프·득점·종료 때 위치와 함께 리셋)와 `NewMatch`(새 경기 시작: 파워 게이지). 각 컴포넌트가 자기 범위만 처리한다. |
| 실행 | 순수 정적 `Match/MatchReset.Apply(GameObject, scope)`가 그 오브젝트의 `IMatchResettable`을 모두 부른다. 하나가 예외를 던져도 로그를 남기고 나머지는 계속 리셋한다. |
| 구현 컴포넌트 | `CharacterState`, `CharacterLocomotion`, `PlayerInput`, `PlayerBallHandler`, `CombatController`는 `Kickoff`, `PowerActivationController`, `PowerGauge`는 `NewMatch`를 처리한다. 기존 공개 리셋 메서드는 남긴다(다른 호출자 호환). |
| GameManager | `ClearCharacterState`는 `MatchReset.Apply(…, Kickoff)` 한 줄이 된다. 새 경기 게이지 리셋은 씬 전체 검색 대신 **등록된 캐릭터**에 `NewMatch`를 적용한다. 게이지를 가진 선수는 모두 리셋 대상으로 등록되어 있다. |
| 온라인 소유자 쪽 | 서버가 소유자에게 보내는 리셋 RPC가 위치 이동과 함께 소유자 쪽에서도 `MatchReset.Apply(…, Kickoff)`를 실행한다. 이름도 `ServerRequestTeleport`에서 `ServerRequestKickoffReset`으로 바꿔 의도를 드러낸다. 호스트 소유 선수는 두 번 리셋되지만 모든 리셋이 멱등이라 문제없다. |

## 3. 인터페이스

```csharp
public enum MatchResetScope { Kickoff, NewMatch }

public interface IMatchResettable
{
    void ResetForMatch(MatchResetScope scope);
}

public static class MatchReset
{
    /// <returns>리셋하다 예외를 던진 컴포넌트 수.</returns>
    public static int Apply(GameObject target, MatchResetScope scope);
}
```

## 4. 테스트 계획 (TDD)

- `MatchResetTests`
  - 오브젝트의 모든 `IMatchResettable`이 같은 범위로 불린다.
  - 하나가 예외를 던져도 나머지는 리셋되고, 예외는 로그로 남으며 실패 수가 돌아온다.
  - null 대상은 아무것도 하지 않는다.
  - 실제 선수 구성(`CharacterState`, `CharacterLocomotion`, `CombatController`)에서 `Kickoff`가 기절을 풀고, 스태미나를 채우고, 전투 쿨다운을 비운다.
  - `NewMatch`는 파워 게이지를 비우고, `Kickoff`는 게이지를 건드리지 않는다.
- 전체 EditMode.
- 수동: 온라인 경기에서 게스트가 스태미나를 다 쓴 상태로 득점이 나면, 킥오프 뒤 게스트 스태미나가 가득 찬다.
