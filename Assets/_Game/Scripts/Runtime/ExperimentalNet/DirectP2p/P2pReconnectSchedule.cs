using System.Collections.Generic;

/// <summary>
/// 실패한 직접 연결을 언제 다시 시도할지 정한다. 간격을 늘려 가며 정해진 횟수만 시도하고,
/// 연결이 한동안 유지되면 횟수를 처음부터 다시 센다.
/// </summary>
public sealed class P2pReconnectSchedule
{
    /// <summary>다시 열린 뒤 이만큼은 중계로 오던 데이터가 뒤늦게 올 수 있다.</summary>
    public const float SwitchBackSeconds = 3f;
    /// <summary>이만큼 유지된 연결은 안정된 것으로 보고 시도 횟수를 되돌린다.</summary>
    public const float StableSeconds = 30f;
    private static readonly float[] DelaysSeconds = { 2f, 5f, 10f, 20f, 40f };

    private readonly Dictionary<ulong, int> failures = new Dictionary<ulong, int>();
    private readonly Dictionary<ulong, float> dueAt = new Dictionary<ulong, float>();
    private readonly Dictionary<ulong, float> openedAt = new Dictionary<ulong, float>();
    private readonly Dictionary<ulong, float> switchingBackUntil = new Dictionary<ulong, float>();

    public static int MaxReconnects => DelaysSeconds.Length;

    public void Failed(ulong peerId, float nowSeconds)
    {
        if (openedAt.TryGetValue(peerId, out float since) && nowSeconds - since >= StableSeconds)
            failures.Remove(peerId);

        failures.TryGetValue(peerId, out int count);
        openedAt.Remove(peerId);
        if (count >= DelaysSeconds.Length)
            return;

        failures[peerId] = count + 1;
        dueAt[peerId] = nowSeconds + DelaysSeconds[count];
    }

    public void Opened(ulong peerId, bool wasRelayed, float nowSeconds)
    {
        dueAt.Remove(peerId);
        openedAt[peerId] = nowSeconds;
        if (wasRelayed)
            switchingBackUntil[peerId] = nowSeconds + SwitchBackSeconds;
    }

    public bool IsSwitchingBack(ulong peerId, float nowSeconds) =>
        switchingBackUntil.TryGetValue(peerId, out float until) && nowSeconds < until;

    /// <summary>지금 다시 시도할 상대를 <paramref name="due"/>에 담고 예약에서 뺀다.</summary>
    public void TakeDue(float nowSeconds, List<ulong> due)
    {
        due.Clear();
        foreach (KeyValuePair<ulong, float> pair in dueAt)
            if (nowSeconds >= pair.Value)
                due.Add(pair.Key);
        foreach (ulong peerId in due)
            dueAt.Remove(peerId);
    }

    public void Forget(ulong peerId)
    {
        failures.Remove(peerId);
        dueAt.Remove(peerId);
        openedAt.Remove(peerId);
        switchingBackUntil.Remove(peerId);
    }

    public void Clear()
    {
        failures.Clear();
        dueAt.Clear();
        openedAt.Clear();
        switchingBackUntil.Clear();
    }
}
