/// <summary>
/// 주소 후보를 종류별로 센다. 직접 연결이 왜 안 됐는지 로그로 가리는 데 쓴다.
/// public이 0이면 공인 주소를 알아내지 못한 것이고, 양쪽 다 있는데 실패하면 공유기나 방화벽이 막은 것으로 볼 수 있다.
/// </summary>
public sealed class IceCandidateTally
{
    private int host;
    private int publicAddress;
    private int turn;
    private int rejected;

    public void Add(string candidate)
    {
        if (candidate.Contains(" typ host"))
            host++;
        else if (candidate.Contains(" typ srflx") || candidate.Contains(" typ prflx"))
            publicAddress++;
        else if (candidate.Contains(" typ relay"))
            turn++;
    }

    public void AddRejected() => rejected++;

    public override string ToString() => $"host={host} public={publicAddress} turn={turn} rejected={rejected}";
}
