using System;
using System.Collections.Generic;

public sealed class P2pConnectionAttempt
{
    private const float OperationTimeoutSeconds = 15f;
    // 경기 중에는 이동 정보가 초당 수십 번 오므로, 이만큼 조용하면 끊긴 것으로 본다.
    private const float SilenceTimeoutSeconds = 3f;
    // 이 화면이 잠깐 멈췄다 돌아온 시간을 상대의 침묵으로 세지 않는다.
    private const float MaxSilenceStepSeconds = 0.25f;
    private const string GameplayChannelLabel = "gameplay-v1";
    private const string MovementChannelLabel = "movement-v1";

    private readonly P2pSessionKey session;
    private readonly ulong localPeerId;
    private readonly ulong remotePeerId;
    private readonly bool isOfferer;
    private readonly IRealtimePeerConnection peerConnection;
    private readonly P2pSignalInbox inbox;
    private readonly Queue<string> pendingCandidates = new Queue<string>();

    private IRealtimeDataChannel gameplayChannel;
    // 이동 정보 전용. 아직 열리지 않았거나 없으면 gameplayChannel로 보낸다.
    private IRealtimeDataChannel movementChannel;
    private float operationStartedAt;
    private float currentTimeSeconds;
    private float silentSeconds;
    private bool hasReceivedGameplay;
    private string operationName;
    private bool hasRemoteDescription;
    private bool disposed;
    private readonly IceCandidateTally localCandidates = new IceCandidateTally();
    private readonly IceCandidateTally remoteCandidates = new IceCandidateTally();

    public P2pAttemptState State { get; private set; } = P2pAttemptState.Idle;
    public IRealtimeDataChannel GameplayChannel => gameplayChannel;
    public ushort AttemptNumber => session.Attempt;
    /// <summary>실패 원인을 가리는 데 쓰는 주소 후보 개수. 주소 자체는 담지 않는다.</summary>
    public string CandidateSummary => $"local({localCandidates}) remote({remoteCandidates})";

    public event Action<DirectP2pSignal> SignalProduced;
    public event Action<P2pAttemptState, P2pDiagnosticEvent> StateChanged;
    public event Action<byte[]> GameplayMessageReceived;

    public P2pConnectionAttempt(P2pSessionKey session, ulong localPeerId, IRealtimePeerConnection peerConnection, P2pSignalInbox inbox)
    {
        if (!session.Contains(localPeerId))
            throw new ArgumentException("The local peer must belong to the session.", nameof(localPeerId));

        this.session = session;
        this.localPeerId = localPeerId;
        remotePeerId = session.LowerPeerId == localPeerId ? session.HigherPeerId : session.LowerPeerId;
        isOfferer = localPeerId == session.LowerPeerId;
        this.peerConnection = peerConnection ?? throw new ArgumentNullException(nameof(peerConnection));
        this.inbox = inbox ?? throw new ArgumentNullException(nameof(inbox));
        peerConnection.LocalCandidateReady += HandleLocalCandidate;
        peerConnection.DataChannelReceived += HandleDataChannel;
        peerConnection.TransportStateChanged += HandleTransportState;
    }

    public void Start(float nowSeconds)
    {
        currentTimeSeconds = nowSeconds;
        if (State != P2pAttemptState.Idle)
            return;

        if (!isOfferer)
        {
            BeginWaitingForConnection("started", "waiting for offer");
            DrainInbox(nowSeconds);
            return;
        }

        gameplayChannel = peerConnection.CreateOrderedReliableChannel(GameplayChannelLabel);
        if (gameplayChannel == null || gameplayChannel.Label != GameplayChannelLabel)
        {
            Fail("creating data channel", "channel creation failed");
            return;
        }

        AttachGameplayChannel(gameplayChannel);
        AttachMovementChannel(peerConnection.CreateUnreliableChannel(MovementChannelLabel));
        BeginOperation(P2pAttemptState.CreatingOffer, "creating offer", nowSeconds, peerConnection.CreateOffer, CompleteOfferCreated);
        DrainInbox(nowSeconds);
    }

    public bool Receive(DirectP2pSignal signal, float nowSeconds)
    {
        currentTimeSeconds = nowSeconds;
        if (IsTerminal || !signal.IsValid || signal.Session != session || signal.SenderId != remotePeerId || signal.RecipientId != localPeerId)
            return false;

        switch (signal.Kind)
        {
            case DirectP2pSignalKind.Candidate:
                remoteCandidates.Add(signal.Payload);
                if (!hasRemoteDescription)
                {
                    pendingCandidates.Enqueue(signal.Payload);
                    return true;
                }

                AddRemoteCandidate(signal.Payload);
                return true;

            case DirectP2pSignalKind.Offer:
                if (isOfferer || State != P2pAttemptState.Connecting)
                {
                    Fail("receiving signal", "unexpected offer");
                    return false;
                }

                BeginOperation(P2pAttemptState.ApplyingOffer, "applying offer", nowSeconds,
                    completed => peerConnection.SetRemoteDescription(signal.Payload, true, completed),
                    CompleteOfferApplied);
                return true;

            case DirectP2pSignalKind.Answer:
                if (!isOfferer || State != P2pAttemptState.Connecting)
                {
                    Fail("receiving signal", "unexpected answer");
                    return false;
                }

                BeginOperation(P2pAttemptState.ApplyingAnswer, "applying answer", nowSeconds,
                    completed => peerConnection.SetRemoteDescription(signal.Payload, false, completed),
                    CompleteAnswerApplied);
                return true;

            default:
                Fail("receiving signal", "unknown signal kind");
                return false;
        }
    }

    public void Tick(float nowSeconds)
    {
        float elapsedSeconds = nowSeconds - currentTimeSeconds;
        currentTimeSeconds = nowSeconds;
        if (State == P2pAttemptState.Open)
        {
            TickSilence(elapsedSeconds);
            return;
        }

        if (State == P2pAttemptState.Connecting && gameplayChannel?.IsOpen == true)
        {
            HandleChannelOpened();
            return;
        }

        if (IsTerminal || nowSeconds - operationStartedAt <= OperationTimeoutSeconds)
            return;

        if (operationName != null)
            Fail(operationName, "operation timed out");
        else if (State == P2pAttemptState.Connecting)
            Fail("opening channel", "peer negotiation timed out");
    }

    public bool TrySend(byte[] payload)
    {
        if (State != P2pAttemptState.Open || gameplayChannel == null)
            return false;

        // 이동 정보 하나를 잃었다고 뒤의 이동과 전투가 다시 보내기를 기다리지 않게 따로 보낸다.
        bool useMovementChannel = movementChannel?.IsOpen == true && NgoGameplayRelayPolicy.CanBeLost(payload);
        (useMovementChannel ? movementChannel : gameplayChannel).Send(payload);
        return true;
    }

    public void Stop(string reason)
    {
        if (disposed || IsTerminal)
            return;

        DisposePeer();
        inbox.Remove(session);
        Transition(P2pAttemptState.Closed, "stopped", "stop", reason);
    }

    /// <summary>상대가 이미 이 직접 연결을 포기했음을 알았을 때, 이쪽도 끝낸다.</summary>
    public void Abandon(string reason) => Fail("direct connection", reason);

    private void TickSilence(float elapsedSeconds)
    {
        // 대기실에서는 주고받는 데이터가 없으므로, 경기 데이터가 한 번이라도 온 뒤부터 센다.
        if (!hasReceivedGameplay)
            return;

        silentSeconds += Math.Min(elapsedSeconds, MaxSilenceStepSeconds);
        if (silentSeconds >= SilenceTimeoutSeconds)
            Fail("receiving gameplay", "no gameplay data arrived");
    }

    private void CompleteOfferCreated(RealtimeOperationResult result)
    {
        if (!RequireSuccess(result, P2pAttemptState.CreatingOffer))
            return;

        BeginOperation(P2pAttemptState.ApplyingOffer, "applying local offer", currentTimeSeconds,
            completed => peerConnection.SetLocalDescription(result.Sdp, true, completed),
            completed => CompleteLocalDescription(completed, DirectP2pSignalKind.Offer, result.Sdp));
    }

    private void CompleteOfferApplied(RealtimeOperationResult result)
    {
        if (!RequireSuccess(result, P2pAttemptState.ApplyingOffer))
            return;

        hasRemoteDescription = true;
        ApplyPendingCandidates();
        if (IsTerminal)
            return;

        BeginOperation(P2pAttemptState.CreatingAnswer, "creating answer", currentTimeSeconds, peerConnection.CreateAnswer, CompleteAnswerCreated);
    }

    private void CompleteAnswerCreated(RealtimeOperationResult result)
    {
        if (!RequireSuccess(result, P2pAttemptState.CreatingAnswer))
            return;

        BeginOperation(P2pAttemptState.ApplyingAnswer, "applying local answer", currentTimeSeconds,
            completed => peerConnection.SetLocalDescription(result.Sdp, false, completed),
            completed => CompleteLocalDescription(completed, DirectP2pSignalKind.Answer, result.Sdp));
    }

    private void CompleteAnswerApplied(RealtimeOperationResult result)
    {
        if (!RequireSuccess(result, P2pAttemptState.ApplyingAnswer))
            return;

        hasRemoteDescription = true;
        ApplyPendingCandidates();
        if (State == P2pAttemptState.ApplyingAnswer)
            BeginWaitingForConnection("remote description applied", "opening channel");
    }

    private void CompleteLocalDescription(RealtimeOperationResult result, DirectP2pSignalKind kind, string sdp)
    {
        P2pAttemptState expectedState = kind == DirectP2pSignalKind.Offer ? P2pAttemptState.ApplyingOffer : P2pAttemptState.ApplyingAnswer;
        if (!RequireSuccess(result, expectedState))
            return;

        if (!DirectP2pSignal.TryCreate(session, localPeerId, remotePeerId, kind, sdp, out DirectP2pSignal signal, out _))
        {
            Fail("creating signal", "local description was invalid");
            return;
        }

        BeginWaitingForConnection("signal produced", kind.ToString());
        SignalProduced?.Invoke(signal);
    }

    private void BeginWaitingForConnection(string eventName, string operation)
    {
        operationName = null;
        operationStartedAt = currentTimeSeconds;
        Transition(P2pAttemptState.Connecting, eventName, operation, null);
    }

    private void BeginOperation(P2pAttemptState state, string operation, float nowSeconds, Action<Action<RealtimeOperationResult>> begin, Action<RealtimeOperationResult> completed)
    {
        operationName = operation;
        operationStartedAt = nowSeconds;
        Transition(state, "started", operation, null);
        begin(result =>
        {
            if (IsTerminal || operationName != operation)
                return;

            completed(result);
        });
    }

    private bool RequireSuccess(RealtimeOperationResult result, P2pAttemptState expectedState)
    {
        if (IsTerminal || State != expectedState)
            return false;

        if (!result.Succeeded)
        {
            Fail(operationName, "operation failed");
            return false;
        }

        return true;
    }

    private void HandleLocalCandidate(string candidate)
    {
        // 보낼 수 없는 후보(빈 값 등) 하나 때문에 다른 후보로 될 연결까지 끝내지 않는다.
        if (IsTerminal || !DirectP2pSignal.TryCreate(session, localPeerId, remotePeerId, DirectP2pSignalKind.Candidate, candidate, out DirectP2pSignal signal, out _))
            return;

        localCandidates.Add(candidate);
        SignalProduced?.Invoke(signal);
    }

    private void HandleDataChannel(IRealtimeDataChannel channel)
    {
        if (!IsTerminal && !isOfferer && movementChannel == null && channel?.Label == MovementChannelLabel)
        {
            AttachMovementChannel(channel);
            return;
        }

        if (IsTerminal || isOfferer || gameplayChannel != null || channel == null || channel.Label != GameplayChannelLabel)
        {
            Fail("receiving data channel", "unexpected data channel");
            return;
        }

        gameplayChannel = channel;
        AttachGameplayChannel(channel);
    }

    private void AttachGameplayChannel(IRealtimeDataChannel channel)
    {
        channel.Opened += HandleChannelOpened;
        channel.Closed += HandleChannelClosed;
        channel.MessageReceived += HandleGameplayMessage;
    }

    private void AttachMovementChannel(IRealtimeDataChannel channel)
    {
        if (channel == null)
            return;

        movementChannel = channel;
        channel.MessageReceived += HandleGameplayMessage;
    }

    private void HandleChannelOpened()
    {
        if (IsTerminal || State == P2pAttemptState.Open)
            return;

        operationName = null;
        inbox.Remove(session);
        Transition(P2pAttemptState.Open, "data channel opened", "opening channel", null);
    }

    private void HandleChannelClosed()
    {
        if (!IsTerminal)
            Fail("data channel", "channel closed");
    }

    private void HandleGameplayMessage(byte[] payload)
    {
        if (IsTerminal || payload == null)
            return;

        hasReceivedGameplay = true;
        silentSeconds = 0f;
        GameplayMessageReceived?.Invoke(payload);
    }

    private void HandleTransportState(string state)
    {
        if (!IsTerminal && (string.Equals(state, "failed", StringComparison.OrdinalIgnoreCase) || string.Equals(state, "closed", StringComparison.OrdinalIgnoreCase)))
            Fail("transport", "terminal transport state");
    }

    private void ApplyPendingCandidates()
    {
        while (pendingCandidates.Count > 0)
            AddRemoteCandidate(pendingCandidates.Dequeue());
    }

    // 이 PC가 쓸 수 없는 후보가 섞여 있을 수 있다. 거절된 것만 건너뛰고 나머지로 계속 시도한다.
    private void AddRemoteCandidate(string candidate)
    {
        if (!peerConnection.TryAddIceCandidate(candidate, out _))
            remoteCandidates.AddRejected();
    }

    private void DrainInbox(float nowSeconds)
    {
        foreach (DirectP2pSignal signal in inbox.Drain(session, localPeerId))
        {
            if (!Receive(signal, nowSeconds) || IsTerminal)
                return;
        }
    }

    private void Fail(string operation, string reason)
    {
        if (IsTerminal)
            return;

        DisposePeer();
        inbox.Remove(session);
        Transition(P2pAttemptState.Failed, "failed", operation, reason);
    }

    private void DisposePeer()
    {
        if (disposed)
            return;

        disposed = true;
        if (gameplayChannel != null)
        {
            gameplayChannel.Opened -= HandleChannelOpened;
            gameplayChannel.Closed -= HandleChannelClosed;
            gameplayChannel.MessageReceived -= HandleGameplayMessage;
            gameplayChannel.Dispose();
            gameplayChannel = null;
        }

        if (movementChannel != null)
        {
            movementChannel.MessageReceived -= HandleGameplayMessage;
            movementChannel.Dispose();
            movementChannel = null;
        }

        peerConnection.LocalCandidateReady -= HandleLocalCandidate;
        peerConnection.DataChannelReceived -= HandleDataChannel;
        peerConnection.TransportStateChanged -= HandleTransportState;
        peerConnection.Dispose();
    }

    private bool IsTerminal => State == P2pAttemptState.Failed || State == P2pAttemptState.Closed;

    private void Transition(P2pAttemptState state, string eventName, string operation, string reason)
    {
        State = state;
        StateChanged?.Invoke(state, new P2pDiagnosticEvent(session, remotePeerId, isOfferer, eventName, operation, reason));
    }
}
