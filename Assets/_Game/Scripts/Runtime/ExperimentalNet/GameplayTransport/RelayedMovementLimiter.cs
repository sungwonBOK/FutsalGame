using System.Collections.Generic;

/// <summary>
/// 방장을 거치는 이동 정보를 상대마다 초당 약 25번으로 줄인다. 방장은 모두의 데이터를 넘겨주므로
/// 직접 연결과 같은 빈도로 보내면 방장의 업로드가 몰린다. 빠진 사이는 받는 쪽이 속도로 예측한다.
/// </summary>
public sealed class RelayedMovementLimiter
{
    private const float MinIntervalSeconds = 0.03f;

    private readonly Dictionary<ulong, float> lastSentAt = new Dictionary<ulong, float>();

    public bool TryPass(ulong recipientId, float nowSeconds)
    {
        if (lastSentAt.TryGetValue(recipientId, out float last) && nowSeconds - last < MinIntervalSeconds)
            return false;

        lastSentAt[recipientId] = nowSeconds;
        return true;
    }
}
