# Direct P2P Rebuild Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use `superpowers:executing-plans` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the failed legacy WebRTC path with a direct, observable, one-channel WebRTC mesh that lets one through six MPS participants start a match only after the required direct links and player-ready acknowledgements are complete.

**Architecture:** MPS/NGO remains the room-control and peer-addressed signaling plane. New namespaced `Signaling`, `DirectP2p`, and `GameplayTransport` layers own setup, one-peer attempts, six-player mesh readiness, and packet routing. Movement, combat, and ball retain their existing domain algorithms/codecs but consume `IGameplayTransport`; no gameplay packet travels through NGO/MPS.

**Tech Stack:** Unity 6000.5.3f1, C#, Unity Netcode for GameObjects, Unity Multiplayer Services, `com.unity.webrtc` 3.0.0-pre.8, NUnit EditMode tests.

## Global Constraints

- Work on `develop`; inspect `git status`, Issue #10, and active Unity Editor state before every implementation task. Preserve unrelated work.
- Do not edit `.unity`, `.prefab`, `.asset`, Input Asset, Package, or ProjectSettings YAML directly. Do not change packages for this rebuild.
- MPS/NGO is limited to room membership, player-ready/start authority, and addressed SDP/ICE signaling. It must expose no gameplay-packet API.
- For two through six players, each participant requires a direct link to every other participant. One MPS player may start without a remote link; two through six require a complete mesh and every participant's `Game ready` acknowledgement.
- Each direct peer pair creates exactly one ordered, reliable `gameplay-v1` DataChannel. Do not restore the legacy four-channel design, automatic reconnect, Relay gameplay fallback, or host gameplay forwarding.
- A `P2pConnectionAttempt` owns one immutable room-plus-ordered-peer session key, one remote peer, one realtime peer connection, and one terminal lifecycle.
- Do not log SDP or ICE contents. All diagnostics include session key, remote peer ID, local role, event, state, and explicit operation/reason. Every asynchronous WebRTC operation emits started and one of completed, failed, or timed-out.
- Remove the legacy P2P implementation during the cutover task; do not keep a compatibility path. Keep only movement/combat/ball domain algorithms and codecs that the new transport consumes.
- Run focused EditMode tests after each task and the full EditMode suite after cutover. Do not claim Unity Play Mode, LAN, Windows build, MPS, or internet success without actual evidence. Do not force-kill a Unity Editor to run batch tests.
- Post an Issue #10 start comment before implementation and a completion/risk update after each independently testable task. Commit/push only with explicit user authorization.

## Target File Structure

```text
Assets/_Game/Scripts/Runtime/ExperimentalNet/
  Signaling/
    DirectP2pSignal.cs
    P2pSessionKey.cs
    P2pSignalInbox.cs
    P2pSignalFrameCodec.cs
    NgoPeerSignalTransport.cs
  DirectP2p/
    P2pAttemptState.cs
    IRealtimePeerConnection.cs
    UnityWebRtcPeerConnection.cs
    P2pConnectionAttempt.cs
    P2pMeshController.cs
    P2pConnectionDiagnostics.cs
  GameplayTransport/
    GameplayPacket.cs
    GameplayPacketCodec.cs
    IGameplayTransport.cs
    P2pGameplayTransport.cs
  GameplaySync/
    DirectP2pMovementSync.cs
    DirectP2pCombatSync.cs
    DirectP2pBallSync.cs
```

The legacy `ExperimentalNet/P2P/` transport files are removed at Task 8. The reusable codecs and pure policies move into `GameplaySync` only when their existing public names would otherwise collide; preserve `.meta` files for any moved scripts.

---

### Task 1: Define session-scoped signaling and bounded early delivery [completed]

**Files:**
- Create: `Assets/_Game/Scripts/Runtime/ExperimentalNet/Signaling/P2pSessionKey.cs`
- Create: `Assets/_Game/Scripts/Runtime/ExperimentalNet/Signaling/DirectP2pSignal.cs`
- Create: `Assets/_Game/Scripts/Runtime/ExperimentalNet/Signaling/P2pSignalInbox.cs`
- Create: `Assets/_Game/Scripts/Runtime/ExperimentalNet/Signaling/P2pSignalFrameCodec.cs`
- Create: `Assets/_Game/Scripts/Tests/EditMode/ExperimentalNet/DirectP2pSignalInboxTests.cs`
- Create: `Assets/_Game/Scripts/Tests/EditMode/ExperimentalNet/DirectP2pSignalFrameCodecTests.cs`

**Interfaces:**

```csharp
public readonly struct P2pSessionKey { public string RoomId { get; } public ulong LowerPeerId { get; } public ulong HigherPeerId { get; } }
public enum DirectP2pSignalKind : byte { Offer, Answer, Candidate }
public readonly struct DirectP2pSignal { public P2pSessionKey Session { get; } public ulong SenderId { get; } public ulong RecipientId { get; } public DirectP2pSignalKind Kind { get; } public string Payload { get; } }
public sealed class P2pSignalInbox {
    public bool TryStore(DirectP2pSignal signal, out string reason);
    public IReadOnlyList<DirectP2pSignal> Drain(P2pSessionKey session, ulong localPeerId);
    public void Remove(P2pSessionKey session);
}
```

- [ ] Write failing tests for canonical peer ordering, rejection of self/empty/oversized signals, candidate-before-attempt retention, delivery order, and eviction at 15 session keys, 32 signals per key, or 64 KiB per key.
- [ ] Run the two focused EditMode fixtures and confirm they fail because the contracts do not exist.
- [ ] Implement immutable session keys derived from a non-empty MPS room/session ID and two distinct peer IDs. Implement the inbox without a special `Ready` signal; retain matching Offer, Answer, and Candidate signals only.
- [ ] Implement the frame codec so it round-trips only valid envelopes and fragments payloads below the existing NGO 900-byte payload limit. It must reject inconsistent fragments and never include SDP/candidate contents in diagnostic text.
- [ ] Re-run both focused fixtures and inspect `git diff --check`.

### Task 2: Build the fake-driven one-peer negotiation state machine [completed]

**Files:**
- Create: `Assets/_Game/Scripts/Runtime/ExperimentalNet/DirectP2p/P2pAttemptState.cs`
- Create: `Assets/_Game/Scripts/Runtime/ExperimentalNet/DirectP2p/IRealtimePeerConnection.cs`
- Create: `Assets/_Game/Scripts/Runtime/ExperimentalNet/DirectP2p/P2pConnectionDiagnostics.cs`
- Create: `Assets/_Game/Scripts/Runtime/ExperimentalNet/DirectP2p/P2pConnectionAttempt.cs`
- Create: `Assets/_Game/Scripts/Tests/EditMode/ExperimentalNet/P2pConnectionAttemptTests.cs`
- Create: `Assets/_Game/Scripts/Tests/EditMode/ExperimentalNet/Fakes/FakeRealtimePeerConnection.cs`

**Interfaces:**

```csharp
public enum P2pAttemptState { Idle, CreatingOffer, ApplyingOffer, CreatingAnswer, ApplyingAnswer, Connecting, Open, Failed, Closed }
public interface IRealtimePeerConnection : IDisposable {
    event Action<string> LocalCandidateReady;
    event Action<IRealtimeDataChannel> DataChannelReceived;
    event Action<string> TransportStateChanged;
    void CreateOffer(Action<RealtimeOperationResult> completed);
    void CreateAnswer(Action<RealtimeOperationResult> completed);
    void SetLocalDescription(string sdp, bool isOffer, Action<RealtimeOperationResult> completed);
    void SetRemoteDescription(string sdp, bool isOffer, Action<RealtimeOperationResult> completed);
    bool TryAddIceCandidate(string candidate, out string reason);
    IRealtimeDataChannel CreateOrderedReliableChannel(string label);
}
public sealed class P2pConnectionAttempt {
    public event Action<DirectP2pSignal> SignalProduced;
    public event Action<P2pAttemptState, P2pDiagnosticEvent> StateChanged;
    public void Start(float nowSeconds);
    public bool Receive(DirectP2pSignal signal, float nowSeconds);
    public void Tick(float nowSeconds);
    public void Stop(string reason);
}
```

- [ ] Write failing tests with the fake peer for deterministic offerer selection, remote Offer to locally emitted Answer, queued Candidate applied after remote description, exactly one `gameplay-v1` channel, operation timeout, operation failure, and idempotent `Stop`.
- [ ] Run `P2pConnectionAttemptTests` and confirm the expected missing-type failure.
- [ ] Implement the state machine with a 15-second per-operation deadline. Lower peer ID is offerer; it creates the single channel, while the answerer accepts only that label. Any unexpected signal, second channel, async error, timeout, or terminal transport state transitions exactly once to `Failed` with a structured diagnostic.
- [ ] Drain matching inbox signals immediately after `Start`; remove the session's retained signals at `Open`, `Failed`, or `Closed`.
- [ ] Re-run the fixture and review that test diagnostics contain metadata only, never signal payloads.

### Task 3: Adapt Unity WebRTC and NGO signaling without gameplay APIs [completed]

**Files:**
- Create: `Assets/_Game/Scripts/Runtime/ExperimentalNet/DirectP2p/UnityWebRtcPeerConnection.cs`
- Create: `Assets/_Game/Scripts/Runtime/ExperimentalNet/Signaling/NgoPeerSignalTransport.cs`
- Create: `Assets/_Game/Scripts/Tests/EditMode/ExperimentalNet/NgoPeerSignalTransportPolicyTests.cs`
- Modify: `Assets/_Game/Scripts/Tests/EditMode/ExperimentalNet/RoomAndSignalingContractTests.cs`

**Interfaces:**

```csharp
public interface IPeerSignalTransport : IDisposable {
    event Action<DirectP2pSignal> SignalReceived;
    void Start();
    bool TrySend(DirectP2pSignal signal, out string reason);
    void Stop();
}
```

- [ ] Write failing policy tests proving a client sends addressed setup signals only to the Host control plane, the Host validates and forwards unchanged to an active recipient, and `Stop` after NGO/NetworkManager shutdown does not throw.
- [ ] Run the focused fixture and confirm the new transport contract is absent.
- [ ] Implement the Unity WebRTC adapter behind `IRealtimePeerConnection`. Translate callbacks and coroutine operations to exactly one completion callback, dispose channels/peer idempotently, and configure the existing STUN URL only. Do not add TURN credentials.
- [ ] Implement the NGO adapter with a new message name/version, frame codec, reassembly bounded by the Task 1 limits, and lifecycle guards around `CustomMessagingManager`. It does not inspect or mutate negotiation state.
- [ ] Re-run focused transport tests and verify the old relay type is not referenced by any new file.

### Task 4: Assemble and test the one-to-six participant mesh controller [completed]

**Files:**
- Create: `Assets/_Game/Scripts/Runtime/ExperimentalNet/DirectP2p/P2pMeshController.cs`
- Create: `Assets/_Game/Scripts/Tests/EditMode/ExperimentalNet/P2pMeshControllerTests.cs`

**Interfaces:**

```csharp
public sealed class P2pMeshController : MonoBehaviour {
    public bool IsMeshOpen { get; }
    public event Action<ulong, P2pAttemptState, P2pDiagnosticEvent> PeerStateChanged;
    public void Configure(string roomId, ulong localPeerId, IReadOnlyCollection<ulong> participants);
    public bool ReceiveSignal(DirectP2pSignal signal);
    public bool TryGetOpenLink(ulong peerId, out IRealtimeDataChannel channel);
    public void Shutdown(string reason);
}
```

- [ ] Write failing pure-policy tests for zero peers (open), one required peer, six-player complete mesh requirements, participant removal, and wrong-session rejection.
- [ ] Write fake-based integration tests that configure three logical peers and assert one attempt per remote pair, no self-attempt, and no `IsMeshOpen` until every required link is open.
- [ ] Implement controller ownership: one attempt per remote peer, shared inbox delivery only to the matching immutable key, and no attempt reuse after terminal state. It may aggregate readiness but never parses SDP/ICE or routes gameplay frames.
- [ ] Re-run the fixture and confirm a six-player client needs five opened links; record that a full six-player room contains fifteen total peer-pair connections.

### Task 5: Introduce transport-neutral gameplay packets and port movement [completed]

**Files:**
- Create: `Assets/_Game/Scripts/Runtime/ExperimentalNet/GameplayTransport/GameplayPacket.cs`
- Create: `Assets/_Game/Scripts/Runtime/ExperimentalNet/GameplayTransport/GameplayPacketCodec.cs`
- Create: `Assets/_Game/Scripts/Runtime/ExperimentalNet/GameplayTransport/IGameplayTransport.cs`
- Create: `Assets/_Game/Scripts/Runtime/ExperimentalNet/GameplayTransport/P2pGameplayTransport.cs`
- Create: `Assets/_Game/Scripts/Runtime/ExperimentalNet/GameplaySync/DirectP2pMovementSync.cs`
- Create: `Assets/_Game/Scripts/Tests/EditMode/ExperimentalNet/GameplayPacketCodecTests.cs`
- Create: `Assets/_Game/Scripts/Tests/EditMode/ExperimentalNet/DirectP2pMovementSyncTests.cs`
- Modify: `Assets/_Game/Scripts/Runtime/ExperimentalNet/NetworkPlayerAgent.cs`

**Interfaces:**

```csharp
public enum GameplayPacketType : byte { MovementSnapshot, Combat, BallState, BallEvent, BallAcquireRequest }
public interface IGameplayTransport {
    bool IsReady { get; }
    event Action<ulong, GameplayPacket> PacketReceived;
    bool TryBroadcast(GameplayPacket packet);
    bool TrySendTo(ulong remotePeerId, GameplayPacket packet);
}
```

- [ ] Write failing codec tests for packet type, payload length, invalid/truncated frame rejection, and no accidental cross-type decode.
- [ ] Write failing movement tests using a fake `IGameplayTransport`: local human emits snapshots at 20 Hz; a remote player accepts only its owner peer; snapshots use the existing sequence buffer/interpolation algorithms.
- [ ] Implement bounded packet framing and `P2pGameplayTransport` over only open `gameplay-v1` links. The router dispatches by packet type and source peer; it never exposes NGO/relay calls.
- [ ] Port only movement wiring to `DirectP2pMovementSync`, preserving `P2pPlayerSnapshot`, `P2pSnapshotCodec`, `P2pRemoteSnapshotBuffer`, and `P2pSnapshotPresentation`. Change `NetworkPlayerAgent` to attach the new sync, not the legacy movement replicator.
- [ ] Re-run focused packet/movement tests. Confirm no movement class directly reads `P2pPeerConnectionRegistry.Current`.

### Task 6: Port combat to the new gameplay transport boundary [completed]

**Files:**
- Create: `Assets/_Game/Scripts/Runtime/ExperimentalNet/GameplaySync/DirectP2pCombatSync.cs`
- Create: `Assets/_Game/Scripts/Tests/EditMode/ExperimentalNet/DirectP2pCombatSyncTests.cs`
- Modify: `Assets/_Game/Scripts/Runtime/ExperimentalNet/NetworkPlayerAgent.cs`
- Modify: `Assets/_Game/Scripts/Runtime/ExperimentalNet/P2P/P2pPresentationDispatcher.cs` only if an extracted, transport-neutral presentation helper is necessary

- [ ] Write failing tests using fake transport for target-only interaction requests, broadcast action presentation, duplicate-resolution retention, and defender-local resolution.
- [ ] Run the fixture and confirm the new sync type is absent.
- [ ] Port the current combat algorithm from `P2pCombatReplicator` without changing action IDs, request/result semantics, timing, `CombatController` rule calls, or presentation semantics. Send `GameplayPacketType.Combat` frames through `IGameplayTransport`.
- [ ] Change `NetworkPlayerAgent` to attach the new combat sync. Keep the presentation dispatcher only as a presentation concern; it must not acquire a peer connection or send packets.
- [ ] Re-run focused combat tests and manually inspect that no combat class references the legacy registry or channel enum.

### Task 7: Port ball authority and synchronization to the new transport boundary [completed]

**Files:**
- Create: `Assets/_Game/Scripts/Runtime/ExperimentalNet/GameplaySync/DirectP2pBallSync.cs`
- Create: `Assets/_Game/Scripts/Tests/EditMode/ExperimentalNet/DirectP2pBallSyncTests.cs`
- Modify: `Assets/_Game/Scripts/Runtime/ExperimentalNet/NetworkBall.cs`

- [ ] Write failing tests with fake transport for state broadcast, targeted acquire request, authority-transfer event, sequence/epoch rejection, and disconnect-safe free-ball behavior.
- [ ] Run the fixture and confirm the new sync type is absent.
- [ ] Extract the existing pure authority/codec behavior from `BallAuthorityController` into the new sync while preserving `P2pBallAuthorityPolicy`, `P2pBallProtocol`, current owner resolution, action presentation, and epoch/sequence rules.
- [ ] Make `NetworkBall` use `DirectP2pBallSync` to select direct authority only when `IGameplayTransport.IsReady`; retain NGO transform only before match P2P readiness, never as direct-P2P gameplay fallback after the match starts.
- [ ] Re-run focused ball tests and verify all state/event/acquire messages have an explicit `GameplayPacketType`.

### Task 8: Perform atomic Lobby cutover and remove the legacy P2P implementation [completed]

**Files:**
- Modify: `Assets/_Game/Scripts/Runtime/ExperimentalNet/LobbyController.cs`
- Modify: `Assets/_Game/Scripts/Runtime/ExperimentalNet/NetworkPlayerAgent.cs`
- Modify: `Assets/_Game/Scripts/Runtime/ExperimentalNet/NetworkBall.cs`
- Delete: `Assets/_Game/Scripts/Runtime/ExperimentalNet/P2P/P2pConnectionCoordinator.cs`
- Delete: `Assets/_Game/Scripts/Runtime/ExperimentalNet/P2P/P2pPeerConnectionRegistry.cs`
- Delete: `Assets/_Game/Scripts/Runtime/ExperimentalNet/P2P/P2pLobbySignalRelay.cs`
- Delete: `Assets/_Game/Scripts/Runtime/ExperimentalNet/P2P/IPeerSignalingTransport.cs`
- Delete: `Assets/_Game/Scripts/Runtime/ExperimentalNet/P2P/P2pPeerReadySignalBuffer.cs`
- Delete: legacy four-channel/reconnect/readiness policy files and their dedicated tests after all references are removed
- Modify/Delete: legacy `P2pMovementReplicator.cs`, `P2pCombatReplicator.cs`, and `BallAuthorityController.cs` after their reusable pure algorithms/codecs are retained by Tasks 5-7
- Create/Modify: replacement `*.meta` only through Unity import; preserve GUIDs for moved retained scripts
- Create: `Assets/_Game/Scripts/Tests/EditMode/ExperimentalNet/P2pMatchStartGateTests.cs`

- [ ] Write failing start-gate tests: one MPS participant may start; two through six require complete local mesh reports and every `Game ready`; a failed link clears readiness and blocks start; stale/wrong-session signals cannot set readiness.
- [ ] Run the focused fixture and capture the expected failure before Lobby changes.
- [ ] Replace `LobbyController` startup/shutdown with `NgoPeerSignalTransport`, `P2pMeshController`, and `P2pGameplayTransport`. Route membership changes to mesh configuration; route incoming signals only to the mesh; report local mesh readiness to the Host; keep MPS room/UI and `gameReadyClientIds` behavior.
- [ ] Remove every legacy connection creation, signal handler, legacy retry coroutine, channel enum use, and direct registry lookup. Delete only the listed files once `rg` confirms zero non-test references; delete obsolete tests in the same change.
- [ ] Re-run focused start-gate tests, then `rg -n 'P2pConnectionCoordinator|P2pPeerConnectionRegistry|P2pLobbySignalRelay|P2pGameplayChannel|P2pReconnectSchedule' Assets` and resolve every production reference.

### Task 9: Compile, document, and prove the staged runtime gates [static/EditMode completed; runtime gates pending]

**Files:**
- Modify: `IMPLEMENTATION_STATUS.md`
- Modify: `docs/superpowers/plans/2026-08-12-direct-p2p-rebuild.md` to tick only actually completed tasks
- Modify: affected EditMode test fixtures only when coverage is missing

- [ ] In the live Unity Editor, wait for import/compilation to settle and record actual Console errors/warnings. Do not call a zero-exit batch invocation without a result XML a passing test run.
- [ ] Run focused EditMode fixtures: `DirectP2pSignalInboxTests`, `DirectP2pSignalFrameCodecTests`, `P2pConnectionAttemptTests`, `NgoPeerSignalTransportPolicyTests`, `P2pMeshControllerTests`, `GameplayPacketCodecTests`, `DirectP2pMovementSyncTests`, `DirectP2pCombatSyncTests`, `DirectP2pBallSyncTests`, and `P2pMatchStartGateTests`.
- [ ] Run the full EditMode suite through Unity Test Runner and save/inspect its result artifact. Run `git diff --check` and inspect the final diff for unrelated generated files.
- [ ] Record only actual evidence in `IMPLEMENTATION_STATUS.md`: new architecture, deleted legacy path, focused/full test counts, and unperformed runtime gates.
- [ ] Execute staged live validation, stopping at the first failed boundary with diagnostic logs: (a) wired LAN Editor↔Editor 1:1 Offer/Answer/ICE/`gameplay-v1` open, (b) Editor↔Windows build 1:1, (c) MPS room with two participants plus `Game ready`/match start, (d) three then six participants with full mesh, direct movement/combat/ball behavior and match start, (e) separate internet test only after TURN configuration. Do not claim a later gate from an earlier result.
- [ ] Post Issue #10 completion/risk comment containing changed system boundaries, exact verification evidence, and remaining live/TURN gates. Do not stage, commit, or push unless separately authorized.

## Plan Self-Review

- Coverage: Tasks 1-4 replace signaling, one-peer negotiation, observability, and mesh readiness; Tasks 5-7 port all direct gameplay categories; Task 8 removes the legacy path and enforces match gating; Task 9 separates static, live LAN/MPS, and internet/TURN proof.
- Type consistency: `P2pSessionKey`, `DirectP2pSignal`, `P2pConnectionAttempt`, `P2pMeshController`, and `IGameplayTransport` are defined before their consumers.
- Scope: no package, scene, prefab, input, TURN credential, automatic reconnect, Relay gameplay, or unrelated gameplay-rule change is included.
