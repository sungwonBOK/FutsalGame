# 캐릭터 상태 권한 경계 (Character State Authority) RFC

작성: 2026-11-17
상태: 구현 완료 (EditMode 316/316)
선행 작업: `2026-11-17-combat-authority-boundary-design.md`, `2026-11-17-combat-authority-phase2-design.md`
담당 이슈: #1 플레이어 / 캐릭터 상태

## 1. 문제

격투 권한 경계 작업 뒤에도 `Characters/` 폴더의 두 파일이 네트워크 코드(`ExperimentalNet`)를 직접 안다.

| 파일 | 직접 아는 것 |
|---|---|
| `CharacterAnimator` | 입력 타입이 P2P 전용 `P2pPresentationAction`, `P2pPresentationCancelStyle` |
| `CharacterState` | `NetworkPlayerAgent`를 직접 찾아 기절 권한(`IsSpawned`/`IsServer`), 넉백 RPC(`ServerApplyKnockback`), 무적 보고 RPC(`ReportInvulnerabilityRpc`)를 부른다 |

- 캐릭터 코드를 테스트하려면 NGO 타입이 필요하고, 오프라인과 온라인의 차이가 상태 클래스 안에 섞여 있다.
- 네트워크 호출이 예외를 던지면(디스폰 직후 RPC 등) 이미 적용한 로컬 상태 뒤의 처리가 끊긴다.

## 2. 결정 사항

| 질문 | 결정 |
|---|---|
| 애니메이터 입력 | `Characters/CharacterActionPose` enum(`Punch`, `CrossPunch`, `Tackle`, `Grab`, `Block`)을 새로 둔다. 메서드는 `PlayActionPose(pose, clipStartOffset, blockDirection)`, `CancelActionPose(bool immediate)`. P2P 타입에서 변환은 `ExperimentalNet`의 `P2pPresentationRouting.TryGetPose`가 한다(알 수 없는 값은 false를 돌려 재생하지 않는다). |
| 상태 권한 형태 | `Characters/ICharacterStateNetwork` 인터페이스: `HasStunAuthority`, `TryRouteKnockback(impulse)`, `ReportInvulnerability(duration)`. 주입이 없으면 오프라인(권한 있음, 넉백 로컬 적용, 보고 없음). |
| 주입 | `NetworkPlayerAgent`가 스폰 때 `ExperimentalNet/NetworkCharacterStateLink`를 `CharacterState.SetNetwork`로 넣고 디스폰 때 뺀다. `ICombatAuthority`와 같은 패턴. 이전 코드도 스폰 전·후를 `IsSpawned`로 갈랐으므로 동작은 같다. |
| 예외 처리 | 네트워크 호출은 로컬 상태(기절·무적)를 먼저 적용한 뒤 부르고, 예외가 나면 로그만 남긴다. 넉백 라우팅이 실패하면 로컬로 밀지 않는다(온라인 비소유자가 밀어도 곧 덮어써지므로). |
| 동작 변화 | 없음(순수 리팩터링). 단, `rb`가 없을 때 오프라인 넉백이 NRE 대신 무시된다. |

목표: 끝나면 `Characters/` 폴더의 어떤 파일도 `ExperimentalNet` 타입을 참조하지 않는다.

## 3. 인터페이스

```csharp
public enum CharacterActionPose : byte { Punch, CrossPunch, Tackle, Grab, Block }

public interface ICharacterStateNetwork
{
    /// <summary>기절 시간을 이 프로세스가 직접 관리해도 되는지.</summary>
    bool HasStunAuthority { get; }

    /// <summary>넉백을 이동 권한자에게 보냈으면 true(로컬로 밀지 않는다).</summary>
    bool TryRouteKnockback(Vector3 impulse);

    /// <summary>로컬에서 시작한 회피 무적을 판정 권한자에게 알린다.</summary>
    void ReportInvulnerability(float duration);
}
```

## 4. 테스트 계획 (TDD)

- `P2pPresentationDispatcherTests`: 모든 P2P 동작이 같은 이름의 포즈로 바뀌고, 범위 밖 값은 false.
- `CharacterStateNetworkTests`
  - 주입이 없으면 기절 권한이 있고, 무적은 로컬에 적용된다.
  - 주입된 네트워크가 권한이 없다고 하면 `HasStunAuthority`가 false.
  - 피격 넉백은 네트워크로 보내지고, 기절은 로컬에 적용된다.
  - 회피 무적은 로컬에 적용되고 네트워크에 보고된다.
  - 네트워크가 예외를 던져도 기절·무적은 적용되고 예외는 로그로 남는다.
  - `SetNetwork(null)`이면 오프라인으로 돌아간다.
- 전체 EditMode.
- 수동(다음 빌드): 온라인에서 피격 넉백, 게스트 회피 무적이 호스트 판정에서 인정되는지.
