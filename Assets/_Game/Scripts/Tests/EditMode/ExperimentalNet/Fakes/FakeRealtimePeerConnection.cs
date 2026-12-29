using System;
using System.Collections.Generic;

public sealed class FakeRealtimePeerConnection : IRealtimePeerConnection
{
    private Action<RealtimeOperationResult> createOfferCompleted;
    private Action<RealtimeOperationResult> createAnswerCompleted;
    private Action<RealtimeOperationResult> setLocalCompleted;
    private Action<RealtimeOperationResult> setRemoteCompleted;

    public event Action<string> LocalCandidateReady;
    public event Action<IRealtimeDataChannel> DataChannelReceived;
    public event Action<string> TransportStateChanged;

    public List<string> CreatedChannelLabels { get; } = new List<string>();
    public List<FakeRealtimeDataChannel> CreatedChannels { get; } = new List<FakeRealtimeDataChannel>();
    public List<string> AddedCandidates { get; } = new List<string>();
    public int DisposeCount { get; private set; }
    public string RejectedCandidate { get; set; }

    public void CreateOffer(Action<RealtimeOperationResult> completed) => createOfferCompleted = completed;
    public void CreateAnswer(Action<RealtimeOperationResult> completed) => createAnswerCompleted = completed;
    public void SetLocalDescription(string sdp, bool isOffer, Action<RealtimeOperationResult> completed) => setLocalCompleted = completed;
    public void SetRemoteDescription(string sdp, bool isOffer, Action<RealtimeOperationResult> completed) => setRemoteCompleted = completed;

    public bool TryAddIceCandidate(string candidate, out string reason)
    {
        reason = null;
        if (candidate == RejectedCandidate)
            return false;
        AddedCandidates.Add(candidate);
        return true;
    }

    public IRealtimeDataChannel CreateOrderedReliableChannel(string label)
    {
        CreatedChannelLabels.Add(label);
        FakeRealtimeDataChannel channel = new FakeRealtimeDataChannel(label);
        CreatedChannels.Add(channel);
        return channel;
    }

    public FakeRealtimeDataChannel MovementChannel { get; private set; }
    public IRealtimeDataChannel CreateUnreliableChannel(string label) => MovementChannel = new FakeRealtimeDataChannel(label);

    public void CompleteCreateOffer(string sdp) => createOfferCompleted(RealtimeOperationResult.Success(sdp));
    public void FailCreateOffer(string reason) => createOfferCompleted(RealtimeOperationResult.Failure(reason));
    public void CompleteCreateAnswer(string sdp) => createAnswerCompleted(RealtimeOperationResult.Success(sdp));
    public void CompleteSetLocal() => setLocalCompleted(RealtimeOperationResult.Success(null));
    public void CompleteSetRemote() => setRemoteCompleted(RealtimeOperationResult.Success(null));
    public void RaiseCandidate(string candidate) => LocalCandidateReady?.Invoke(candidate);
    public void RaiseDataChannel(IRealtimeDataChannel channel) => DataChannelReceived?.Invoke(channel);
    public void RaiseTransportState(string state) => TransportStateChanged?.Invoke(state);
    public void Dispose() => DisposeCount++;
}

public sealed class FakeRealtimeDataChannel : IRealtimeDataChannel
{
    public string Label { get; }
    public bool IsOpen { get; set; }
    public event Action Opened;
    public event Action Closed;
    public event Action<byte[]> MessageReceived;

    public FakeRealtimeDataChannel(string label)
    {
        Label = label;
    }

    public int SentCount { get; private set; }
    public void Send(byte[] payload) => SentCount++;
    public void RaiseOpened() => Opened?.Invoke();
    public void RaiseClosed() => Closed?.Invoke();
    public void RaiseMessage(byte[] payload) => MessageReceived?.Invoke(payload);
    public void Dispose() { }
}
