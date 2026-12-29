using System;
using System.Collections;
using Unity.WebRTC;
using UnityEngine;

public sealed class UnityWebRtcPeerConnection : IRealtimePeerConnection
{
    private readonly MonoBehaviour coroutineHost;
    private readonly RTCPeerConnection peerConnection;
    private readonly bool isLan;
    private bool samplingIce;
    private bool disposed;

    public event Action<string> LocalCandidateReady;
    public event Action<IRealtimeDataChannel> DataChannelReceived;
    public event Action<string> TransportStateChanged;
    public event Action<string> IceDiagnostic;

    public UnityWebRtcPeerConnection(MonoBehaviour coroutineHost, RTCConfiguration configuration, bool isLan)
    {
        this.coroutineHost = coroutineHost ?? throw new ArgumentNullException(nameof(coroutineHost));
        this.isLan = isLan;
        peerConnection = new RTCPeerConnection(ref configuration);
        peerConnection.OnIceCandidate = candidate => LocalCandidateReady?.Invoke(candidate.Candidate);
        peerConnection.OnDataChannel = channel => DataChannelReceived?.Invoke(new UnityRealtimeDataChannel(channel));
        peerConnection.OnConnectionStateChange = state => TransportStateChanged?.Invoke(state.ToString());
        peerConnection.OnIceConnectionChange = state => TransportStateChanged?.Invoke(state.ToString());
    }

    public void StartIceDiagnostics()
    {
        if (disposed || samplingIce)
            return;

        samplingIce = true;
        coroutineHost.StartCoroutine(SampleSelectedPath());
    }

    public void CreateOffer(Action<RealtimeOperationResult> completed) => coroutineHost.StartCoroutine(CreateDescription(peerConnection.CreateOffer(), completed));
    public void CreateAnswer(Action<RealtimeOperationResult> completed) => coroutineHost.StartCoroutine(CreateDescription(peerConnection.CreateAnswer(), completed));

    public void SetLocalDescription(string sdp, bool isOffer, Action<RealtimeOperationResult> completed)
    {
        SetDescription(sdp, isOffer, true, completed);
    }

    public void SetRemoteDescription(string sdp, bool isOffer, Action<RealtimeOperationResult> completed)
    {
        SetDescription(sdp, isOffer, false, completed);
    }

    public bool TryAddIceCandidate(string candidate, out string reason)
    {
        reason = null;
        if (disposed || string.IsNullOrEmpty(candidate))
        {
            reason = "candidate is invalid";
            return false;
        }

        try
        {
            // The gameplay data channel is the only media section in the SDP.
            using RTCIceCandidate iceCandidate = new RTCIceCandidate(new RTCIceCandidateInit
            {
                candidate = candidate,
                sdpMLineIndex = 0
            });
            if (peerConnection.AddIceCandidate(iceCandidate))
                return true;
        }
        catch (ArgumentException)
        {
            // The package exception can include the remote candidate address.
        }

        reason = "candidate was rejected";
        return false;
    }

    public IRealtimeDataChannel CreateOrderedReliableChannel(string label) =>
        CreateChannel(label, new RTCDataChannelInit { ordered = true });

    public IRealtimeDataChannel CreateUnreliableChannel(string label) =>
        CreateChannel(label, new RTCDataChannelInit { ordered = false, maxRetransmits = 0 });

    private IRealtimeDataChannel CreateChannel(string label, RTCDataChannelInit options)
    {
        if (disposed || string.IsNullOrEmpty(label))
            return null;

        return new UnityRealtimeDataChannel(peerConnection.CreateDataChannel(label, options));
    }

    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        peerConnection.OnIceCandidate = null;
        peerConnection.OnDataChannel = null;
        peerConnection.OnConnectionStateChange = null;
        peerConnection.OnIceConnectionChange = null;
        peerConnection.Dispose();
    }

    private IEnumerator SampleSelectedPath()
    {
        string previousPath = null;
        var interval = new WaitForSecondsRealtime(2f);
        while (!disposed)
        {
            RTCStatsReportAsyncOperation operation = peerConnection.GetStats();
            yield return operation;

            string path;
            using (RTCStatsReport report = operation.Value)
            {
                if (disposed)
                    yield break;

                path = WebRtcIceDiagnostics.DescribeSelectedPath(report, isLan);
            }
            if (path != previousPath)
            {
                IceDiagnostic?.Invoke("selected_ice " + path);
                previousPath = path;
            }

            yield return interval;
        }
    }

    private IEnumerator CreateDescription(RTCSessionDescriptionAsyncOperation operation, Action<RealtimeOperationResult> completed)
    {
        yield return operation;
        if (disposed || operation.IsError)
        {
            completed?.Invoke(RealtimeOperationResult.Failure("description creation failed"));
            yield break;
        }

        completed?.Invoke(RealtimeOperationResult.Success(operation.Desc.sdp));
    }

    private void SetDescription(string sdp, bool isOffer, bool isLocal, Action<RealtimeOperationResult> completed)
    {
        if (disposed || string.IsNullOrEmpty(sdp))
        {
            completed?.Invoke(RealtimeOperationResult.Failure("description is invalid"));
            return;
        }

        RTCSessionDescription description = new RTCSessionDescription { type = isOffer ? RTCSdpType.Offer : RTCSdpType.Answer, sdp = sdp };
        try
        {
            RTCSetSessionDescriptionAsyncOperation operation = isLocal
                ? peerConnection.SetLocalDescription(ref description)
                : peerConnection.SetRemoteDescription(ref description);
            coroutineHost.StartCoroutine(CompleteSetDescription(operation, completed));
        }
        catch (Exception)
        {
            completed?.Invoke(RealtimeOperationResult.Failure("description application failed"));
        }
    }

    private IEnumerator CompleteSetDescription(RTCSetSessionDescriptionAsyncOperation operation, Action<RealtimeOperationResult> completed)
    {
        yield return operation;
        completed?.Invoke(!disposed && !operation.IsError
            ? RealtimeOperationResult.Success(null)
            : RealtimeOperationResult.Failure("description application failed"));
    }

    private sealed class UnityRealtimeDataChannel : IRealtimeDataChannel
    {
        private RTCDataChannel channel;
        public string Label => channel?.Label;
        public bool IsOpen => channel != null && channel.ReadyState == RTCDataChannelState.Open;
        public event Action Opened;
        public event Action Closed;
        public event Action<byte[]> MessageReceived;

        public UnityRealtimeDataChannel(RTCDataChannel channel)
        {
            this.channel = channel;
            channel.OnOpen = () => Opened?.Invoke();
            channel.OnClose = () => Closed?.Invoke();
            channel.OnMessage = payload => MessageReceived?.Invoke(payload);
        }

        public void Send(byte[] payload)
        {
            if (IsOpen && payload != null)
                channel.Send(payload);
        }

        public void Dispose()
        {
            if (channel == null)
                return;

            channel.OnOpen = null;
            channel.OnClose = null;
            channel.OnMessage = null;
            channel.Dispose();
            channel = null;
        }
    }
}
