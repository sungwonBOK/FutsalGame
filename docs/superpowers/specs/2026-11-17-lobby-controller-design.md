# 로비 컨트롤러 정리 (LobbyController) RFC

작성: 2026-11-17
상태: 구현 완료 (EditMode 296/296)
담당 이슈: #10 네트워크 / ExperimentalNet

## 1. 문제

`LobbyController`(`LobbyController.cs` 477줄, `LobbyController.Frontend.cs` 434줄)는 `NetworkBehaviour` 하나에 네 가지 책임이 섞여 있다.
- 팀 슬롯 편집
- P2P 참가자·준비 목록 동기화
- 경기 시작 조건 판단
- MPS 방 입장·퇴장과 IMGUI 화면

규칙이 NGO 수명주기 안에 있어서 테스트할 수 없다. 그 결과 실제 버그와 중복이 생겼다.

| 문제 | 내용 |
|---|---|
| 방 나가기 예외 | 호스트가 경기 중 "Return to menu"를 누르면 매번 `ArgumentException: A room ID is required.`가 난다. `ReleaseRoomAsync`가 `p2pRoomId`를 먼저 비우고 `network.Shutdown()`을 부른다. 종료 중 `HandleClientDisconnect` → `RefreshP2pParticipants` → 목록 변경 → `ConfigureP2pPeers`가 빈 방 ID로 아직 살아 있는 메시를 다시 설정한다. |
| 시작 조건 중복 | 실제 시작 판단은 `GetStartBlockReason`(UI 문자열과 판단이 한 메서드)에 있다. `P2pMatchStartGate.CanStart`는 런타임에서 아무도 부르지 않고 테스트만 있다. |
| 참가자 목록 규칙 | "연결됐고 신호 등록을 마친 클라이언트만 참가자, 떠난 참가자의 준비 표시는 지운다"는 규칙이 `RefreshP2pParticipants`의 NetworkList 조작 안에 묻혀 있다. |

## 2. 결정 사항

| 질문 | 결정 |
|---|---|
| 범위 | 판단 규칙을 순수 클래스로 꺼내고, 방 나가기 예외를 고친다. `NetworkBehaviour` 구조, IMGUI, MPS 서비스, 메뉴 UI는 그대로 둔다. |
| 시작 조건 | 순수 `LobbyStartGate`로 옮긴다. 입력 스냅숏(`LobbyStartInputs`)을 받아 막힌 이유 문자열(없으면 빈 문자열)을 돌려준다. 연결 문제 판정(`HasConnectionProblem`)도 함께 옮긴다. 쓰이지 않는 `P2pMatchStartGate.CanStart`와 그 테스트는 지운다. `CanAcceptReadinessReport`는 남긴다. |
| 참가자 목록 | 순수 `P2pParticipantRoster`가 현재 목록·접속자·신호 등록자로부터 뺄 것과 더할 것을 계산한다. 준비 목록 정리(`RetainOnly`)도 여기서 한다. `LobbyController`는 결과만 NetworkList에 적용한다. |
| 예외 수정 | 두 겹으로 막는다. ① `P2pParticipantRoster.CanConfigureMesh`: 메시가 없거나, 방 ID가 비었거나, 네트워크가 꺼지는 중이면 설정하지 않는다. ② `ReleaseRoomAsync`는 방 ID를 비우기 전에 P2P 신호·메시를 먼저 멈춘다. |
| 동작 변화 | 예외가 사라지는 것 외에는 없다. 안내 문구와 우선순위는 그대로다. |

## 3. 제안 인터페이스

```csharp
public readonly struct LobbyStartInputs { /* 방 상태 스냅숏: 접속 인원, 호스트 여부, 준비 상태 등 */ }

public static class LobbyStartGate
{
    public const double ConnectionTimeoutSeconds = 20;
    public static string GetBlockReason(in LobbyStartInputs inputs);      // "" = 시작 가능
    public static bool HasConnectionProblem(bool inRoom, bool matchPlaying, bool needsReady,
        bool hasFailedPeer, bool gameplayReady, double pendingSeconds);
}

public static class P2pParticipantRoster
{
    public static void Plan(IReadOnlyList<ulong> current, IReadOnlyList<ulong> connectedSorted,
        ICollection<ulong> signalingReady, List<ulong> remove, List<ulong> add);
    public static void RetainOnly(IReadOnlyList<ulong> flags, IReadOnlyList<ulong> participants, List<ulong> remove);
    public static bool CanConfigureMesh(bool hasMesh, string roomId, bool isListening, bool shutdownInProgress);
}
```

## 4. 테스트 계획 (TDD)

- `LobbyStartGateTests`: 각 막힘 이유와 우선순위, 1인 MPS 방은 준비 없이 시작, 호스트와 게스트 문구 차이, 연결 문제 판정(실패한 피어, 20초 대기).
- `P2pParticipantRosterTests`: 끊긴 클라이언트와 신호 미등록 클라이언트 제거, 새 등록자는 정렬 순서로 추가, 떠난 참가자의 준비 표시 제거, 빈 방 ID·종료 중에는 메시 설정 안 함.
- 전체 EditMode.
- 수동: LAN 방에서 호스트·게스트 각각 경기 중 나가기, 콘솔에 예외가 없어야 한다.
