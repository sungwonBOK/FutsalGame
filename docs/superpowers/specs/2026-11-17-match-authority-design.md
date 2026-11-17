# 경기 권한 경계 (Match Authority) RFC

작성: 2026-11-17
상태: 구현 완료 (EditMode 347/347)
선행 작업: `2026-11-17-ball-authority-design.md`, `2026-11-17-match-resettable-design.md`
담당 이슈: #5 경기 흐름 / 리셋

## 1. 문제

`ExperimentalNet` 바깥에서 네트워크 타입을 직접 아는 마지막 폴더가 `Match/`다.

| 파일 | 직접 아는 것 |
|---|---|
| `GameManager` | 경기 흐름 권한 `NetworkMatchState.LocalHasAuthority`(2곳), 온라인 여부 `NetworkMatchState.Instance.IsSpawned`(일시정지 타임스케일, 득점 연출), `BroadcastGoalPresentation`, 공 권한 `NetworkBall.LocalHasAuthority`(2곳), `NetworkBall.Instance.ServerTeleport`, 선수 리셋 `NetworkPlayerAgent.ServerRequestKickoffReset` |
| `GoalTrigger` | `NetworkMatchState.LocalHasAuthority`, `NetworkBall.LocalHasAuthority` |

- 경기 흐름을 테스트하려면 NGO 타입이 필요하고, 정적 싱글턴 상태가 테스트 사이에 샐 수 있다.
- 득점 방송이나 리셋 RPC가 예외를 던지면 득점 처리·리셋 루틴이 중간에 끊긴다(점수만 오르고 킥오프가 안 되는 등).

## 2. 결정 사항

| 질문 | 결정 |
|---|---|
| 경기 권한 | `Match/IMatchNetwork`: `HasAuthority`, `IsOnline`, `TryBroadcastGoal(position, playerScored)`. `GameManager.SetNetwork`로 주입하고 공개 `HasMatchAuthority`로 노출. 주입이 없으면 오프라인. |
| 주입 시점 | `NetworkMatchState`가 스폰 때 `GameManager.Instance`에 넣고, 매 프레임 같은 인스턴스인지 확인해 다시 넣는다(씬 로드 순서 대비). 디스폰 때 자기가 넣은 경우만 뺀다. |
| 공 리셋 | `BallController.ResetTo(position, rotation)`: 권한 확인 → 소유 해제 → 물리 복구 → 위치 이동 → 네트워크 순간이동. `IBallNetwork`에 `Teleport(position, rotation)` 추가. `GameManager`의 공 권한 확인은 `BallController.HasAuthority`를 쓴다. |
| 선수 리셋 | `Match/IKickoffResetRelay`: `TryRequestKickoffReset(position, rotation)`. `NetworkPlayerAgent`가 구현(스폰 중이면 소유자에게 지시하고 true). `GameManager`는 컴포넌트 인터페이스로 찾는다. |
| 득점 판정 | `GoalTrigger`는 `GameManager.HasMatchAuthority`와 공의 `BallController.HasAuthority`를 본다. `GameManager.GoalScored`도 권한이 없으면 무시한다(방어). |
| 예외 처리 | 권한 확인 예외 → 권한 없음(경기 상태를 바꾸지 않음). 득점 방송 예외 → 로그 후 로컬 연출, 득점 루틴은 계속. 선수 리셋 지시 예외 → 로그 후 로컬 위치 리셋. 공 순간이동 예외 → 로그, 로컬 위치는 이미 옮김. |
| 동작 변화 | 없음(순수 리팩터링). 클라이언트에서 `GoalScored`가 직접 불려도 무시된다(이전에는 트리거만 막았다). |

목표: 끝나면 `ExperimentalNet` 바깥의 어떤 런타임 파일도 `ExperimentalNet` 타입을 참조하지 않는다.

## 3. 인터페이스

```csharp
public interface IMatchNetwork
{
    bool HasAuthority { get; }
    bool IsOnline { get; }
    /// <summary>득점 연출을 모두에게 방송했으면 true(로컬에서 따로 재생하지 않는다).</summary>
    bool TryBroadcastGoal(Vector3 goalPosition, bool playerScored);
}

public interface IKickoffResetRelay
{
    /// <summary>선수 이동 권한자에게 킥오프 리셋을 지시했으면 true(여기서 위치를 옮기지 않는다).</summary>
    bool TryRequestKickoffReset(Vector3 position, Quaternion rotation);
}

// IBallNetwork에 추가
void Teleport(Vector3 position, Quaternion rotation);
```

## 4. 테스트 계획 (TDD)

- `MatchNetworkTests`(GameManager)
  - 주입 없음 → 권한 있음, 득점이 오르고 로컬 연출.
  - 권한 없는 네트워크 → `GoalScored` 무시.
  - 온라인 권한자 → 득점 연출은 방송.
  - 방송 예외 → 로그, 득점은 오름.
  - 득점 뒤 리셋: 릴레이가 처리하면 위치를 옮기지 않음 / 릴레이가 없거나 false면 시작 위치로 / 릴레이 예외면 로그 후 시작 위치로.
  - 온라인이면 일시정지가 타임스케일을 건드리지 않음.
- `BallControllerNetworkTests`: `ResetTo`가 소유 해제·위치 이동·네트워크 순간이동 / 권한 없으면 아무것도 안 함 / 순간이동 예외면 로그, 위치는 이동.
- 전체 EditMode.
- 수동(다음 빌드): 온라인 득점 연출(양쪽), 득점 뒤 공·선수 리셋, 게스트 일시정지 표시.
