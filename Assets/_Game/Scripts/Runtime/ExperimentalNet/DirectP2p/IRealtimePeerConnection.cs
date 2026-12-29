using System;

public readonly struct RealtimeOperationResult
{
    public bool Succeeded { get; }
    public string Sdp { get; }
    public string Reason { get; }

    private RealtimeOperationResult(bool succeeded, string sdp, string reason)
    {
        Succeeded = succeeded;
        Sdp = sdp;
        Reason = reason;
    }

    public static RealtimeOperationResult Success(string sdp) => new RealtimeOperationResult(true, sdp, null);
    public static RealtimeOperationResult Failure(string reason) => new RealtimeOperationResult(false, null, reason);
}

public interface IRealtimeDataChannel : IDisposable
{
    string Label { get; }
    bool IsOpen { get; }
    event Action Opened;
    event Action Closed;
    event Action<byte[]> MessageReceived;
    void Send(byte[] payload);
}

public interface IRealtimePeerConnection : IDisposable
{
    event Action<string> LocalCandidateReady;
    event Action<IRealtimeDataChannel> DataChannelReceived;
    event Action<string> TransportStateChanged;
    void CreateOffer(Action<RealtimeOperationResult> completed);
    void CreateAnswer(Action<RealtimeOperationResult> completed);
    void SetLocalDescription(string sdp, bool isOffer, Action<RealtimeOperationResult> completed);
    void SetRemoteDescription(string sdp, bool isOffer, Action<RealtimeOperationResult> completed);
    bool TryAddIceCandidate(string candidate, out string reason);
    IRealtimeDataChannel CreateOrderedReliableChannel(string label);
    /// <summary>잃어버린 것을 다시 보내지 않고, 늦은 것을 기다리지도 않는 채널.</summary>
    IRealtimeDataChannel CreateUnreliableChannel(string label);
}
