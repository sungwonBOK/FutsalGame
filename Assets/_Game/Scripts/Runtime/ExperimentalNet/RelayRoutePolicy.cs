using System;

/// <summary>
/// 온라인 방이 Relay에 UDP(DTLS)와 WebSocket(WSS) 중 무엇으로 연결할지 정한다.
/// UDP는 화면이 잠깐 멈춰도 연결이 유지되므로 먼저 쓰고, UDP가 막힌 네트워크에서만 WebSocket으로 다시 시도한다.
/// 플레이어마다 따로 정하며, 방장과 참가자의 방식이 달라도 된다.
/// </summary>
public sealed class RelayRoutePolicy
{
    /// <summary>1초 간격 연결 시도 횟수. UDP가 막혔는지 빨리 알아내야 해서 짧게 잡는다.</summary>
    public const int UdpConnectAttempts = 10;

    public const int WebSocketConnectAttempts = 20;

    /// <summary>
    /// 화면이 멈춘 동안 쌓인 패킷이 이 큐를 넘치면 Relay WebSocket은 로그 없이 닫힌다.
    /// 기본값 128은 1초만 멈춰도 넘칠 수 있다.
    /// </summary>
    public const int PacketQueueSize = 4096;

    private readonly bool webSocketOnly;

    /// <param name="requestedProtocol">시험용 강제 값. "wss"면 항상 WebSocket만 쓴다.</param>
    public RelayRoutePolicy(string requestedProtocol)
    {
        webSocketOnly = string.Equals(requestedProtocol?.Trim(), "wss", StringComparison.OrdinalIgnoreCase);
        UseWebSocket = webSocketOnly;
    }

    public bool UseWebSocket { get; private set; }

    public int ConnectAttempts => UseWebSocket ? WebSocketConnectAttempts : UdpConnectAttempts;

    /// <summary>연결 자체가 안 됐을 때만 WebSocket으로 바꾼다. 다시 시도할 방식이 있으면 true.</summary>
    public bool TryFallBack(bool connectionFailed)
    {
        if (UseWebSocket || !connectionFailed)
            return false;

        UseWebSocket = true;
        return true;
    }

    /// <summary>WebSocket으로도 실패하면 UDP 탓이 아니었으므로 다음에는 UDP부터 다시 시도한다.</summary>
    public void ReportFailure() => UseWebSocket = webSocketOnly;
}
