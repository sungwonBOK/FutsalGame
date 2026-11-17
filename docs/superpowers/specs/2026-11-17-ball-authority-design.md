# 공 권한 경계 (Ball Authority) RFC

작성: 2026-11-17
상태: 구현 완료 (EditMode 335/335)
선행 작업: `2026-11-17-character-state-authority-design.md`
담당 이슈: #3 공 / 슈팅 / 패스

## 1. 문제

`Ball/` 폴더의 두 파일이 네트워크 코드(`ExperimentalNet`)를 직접 안다.

| 파일 | 직접 아는 것 |
|---|---|
| `BallController` | 상태를 바꾸는 8곳에서 정적 `NetworkBall.LocalHasAuthority`, 소유자 변경 때 `NetworkBall.Instance.ServerPublishOwner` |
| `PlayerBallHandler` | `NetworkPlayerAgent`를 직접 찾아 `IsSpawned`/`IsServer`/`IsOwner`/`IsLocalHumanPlayer`로 경로를 고르고, `RequestBallActionRpc`, `BroadcastKickPresentation`, `DirectP2pMovementSync.RemotePlanarVelocity`를 부른다. `BallActionKind` enum도 `NetworkPlayerAgent.cs`에 있다. |

- 공 코드를 테스트하려면 NGO 타입이 필요하고, "누가 공을 바꿔도 되나"와 "어디로 보내나"가 공 로직 사이에 흩어져 있다.
- 소유자 방송이나 RPC가 예외를 던지면 이미 바뀐 공 상태 뒤의 처리(물리 복구 등)가 끊긴다.

## 2. 결정 사항

| 질문 | 결정 |
|---|---|
| 공 권한 | `Ball/IBallNetwork`: `HasAuthority`, `PublishOwner(BallController)`. `BallController.SetNetwork`로 주입하고, 공개 `HasAuthority`로 노출한다. 주입이 없으면 오프라인(항상 권한). `NetworkBall`이 스폰 때 자기 자신을 넣고 디스폰 때 뺀다. |
| 선수 공 동작 | `Ball/IPlayerBallNetwork`: `ForwardsActions`, `RefreshesRemoteSprint`, `IsLocalViewer`, `SendAction`, `TryBroadcastKick`, `TryGetRemoteVelocity`. `NetworkPlayerAgent`가 스폰 때 `ExperimentalNet/NetworkPlayerBallLink`를 넣고 디스폰 때 뺀다. |
| 역할 판단 | NGO 상태(스폰·서버·소유·AI)에서 위 역할을 고르는 규칙은 순수 `PlayerBallNetworkRoles.Resolve`로 두고 EditMode로 검증한다. |
| `BallActionKind` | `Ball/BallActionKind.cs`로 옮긴다(이름·값 그대로라 RPC 직렬화 영향 없음). |
| 다른 호출자 | `GameManager`, `GoalTrigger`, `NetworkCombatReceiver`의 `NetworkBall.LocalHasAuthority`는 이번 범위 밖(경기 흐름 #5)이라 그대로 둔다. |
| 예외 처리 | 권한 확인이 예외를 던지면 권한 없음으로 본다(공을 바꾸지 않음). 소유자 방송·동작 전송이 예외를 던지면 로그만 남기고 로컬 상태 변경은 유지한다. 킥 방송이 실패하면 로컬 연출로 대신 보여준다. |
| 동작 변화 | 없음(순수 리팩터링). 공이 없는 선수에 온 요청은 이전에도 아무 효과가 없었고, 이제 처음부터 무시한다. |

목표: 끝나면 `Ball/` 폴더의 어떤 파일도 `ExperimentalNet` 타입을 참조하지 않는다.

## 3. 인터페이스

```csharp
public interface IBallNetwork
{
    bool HasAuthority { get; }
    void PublishOwner(BallController ball);
}

public interface IPlayerBallNetwork
{
    /// <summary>공 동작을 로컬에서 처리하지 않고 권한자에게 보내야 하는지.</summary>
    bool ForwardsActions { get; }
    /// <summary>권한자에서 원격 선수의 스프린트 방향을 매 프레임 갱신해야 하는지.</summary>
    bool RefreshesRemoteSprint { get; }
    /// <summary>이 선수가 이 화면의 주인공인지(카메라 흔들림).</summary>
    bool IsLocalViewer { get; }
    void SendAction(BallActionKind kind, Vector3 direction, uint possessionRevision);
    /// <summary>킥 연출을 네트워크로 방송했으면 true(로컬에서 따로 재생하지 않는다).</summary>
    bool TryBroadcastKick(Vector3 direction, bool shot);
    /// <summary>원격 선수의 이동 속도를 알면 true.</summary>
    bool TryGetRemoteVelocity(out Vector3 velocity);
}
```

## 4. 테스트 계획 (TDD)

- `BallControllerNetworkTests`: 주입 없음이면 소유 가능 / 권한 없는 네트워크면 획득·해제·정리 거부 / 소유자 변경이 방송됨 / 방송 예외에도 소유 변경 유지·로그 / 권한 확인 예외면 권한 없음·로그 / `SetNetwork(null)`이면 오프라인.
- `PlayerBallNetworkRolesTests`: 스폰 전·서버·게스트 소유자·AI·원격 선수 조합별 역할.
- `PlayerBallHandlerNetworkTests`: 전달 모드의 슛은 보유 리비전과 함께 보내고 공을 놓지 않음 / 오프라인 슛은 공을 놓음 / 킥 연출은 네트워크 방송으로 / 전송 예외에도 크래시 없음·로그 / 공에 권한이 없으면 요청 동작 무시.
- 전체 EditMode.
- 수동(다음 빌드): 게스트 슛·패스·로브·차지·스프린트 드리블, 호스트 쪽 공 소유 이동, 킥 연출과 카메라 흔들림.
