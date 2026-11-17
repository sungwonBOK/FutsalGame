using UnityEngine;

/// <summary>
/// NGO 경기에서 <see cref="CharacterState"/>의 권한을 나눈다.
///  - 기절 시간은 서버가 정하고 복제한다.
///  - 넉백은 이동 권한이 있는 소유자가 적용해야 하므로 서버가 소유자에게 보낸다.
///  - 소유자가 시작한 회피 무적은 서버 판정에서도 인정되도록 서버에 알린다.
/// 스폰 전이나 디스폰 뒤에는 오프라인과 같다.
/// </summary>
public sealed class NetworkCharacterStateLink : ICharacterStateNetwork
{
    private readonly NetworkPlayerAgent agent;

    public NetworkCharacterStateLink(NetworkPlayerAgent agent)
    {
        this.agent = agent;
    }

    private bool IsSpawned => agent != null && agent.IsSpawned;

    public bool HasStunAuthority => !IsSpawned || agent.IsServer;

    public bool TryRouteKnockback(Vector3 impulse)
    {
        if (!IsSpawned)
            return false;

        // 서버가 아니면 아무것도 하지 않는다. 비소유자가 로컬로 밀어도 소유자 위치에 곧 덮어써진다.
        agent.ServerApplyKnockback(impulse);
        return true;
    }

    public void ReportInvulnerability(float duration)
    {
        if (IsSpawned && agent.IsOwner && !agent.IsServer)
            agent.ReportInvulnerabilityRpc(duration);
    }
}
