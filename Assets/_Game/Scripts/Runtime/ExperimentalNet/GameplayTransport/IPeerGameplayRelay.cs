using System;

/// <summary>직접 연결이 안 되는 두 사람의 경기 데이터를 다른 경로로 전달한다.</summary>
public interface IPeerGameplayRelay
{
    /// <summary>(보낸 사람, 내용). 직접 채널로 받은 것과 같은 바이트다.</summary>
    event Action<ulong, byte[]> PayloadReceived;
    bool TrySend(ulong recipientId, byte[] payload);
}
