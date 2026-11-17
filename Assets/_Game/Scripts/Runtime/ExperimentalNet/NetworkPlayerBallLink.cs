using UnityEngine;

/// <summary>NGO 상태로 정한 한 선수의 공 동작 역할.</summary>
public readonly struct PlayerBallNetworkRoles
{
    /// <summary>게스트가 조종하는 자기 선수: 공 동작을 호스트에 보낸다.</summary>
    public bool ForwardsActions { get; }

    /// <summary>호스트에서 본 원격 선수: 눌림 상태만 받으므로 방향은 복제된 캐릭터 방향을 쓴다.</summary>
    public bool RefreshesRemoteSprint { get; }

    /// <summary>다른 컴퓨터가 움직이는 선수: 슛 관성은 복제된 이동 속도를 쓴다.</summary>
    public bool UsesRemoteVelocity { get; }

    /// <summary>이 화면의 주인공(오프라인이거나 내가 조종하는 사람 선수).</summary>
    public bool IsLocalViewer { get; }

    private PlayerBallNetworkRoles(bool forwardsActions, bool refreshesRemoteSprint, bool usesRemoteVelocity, bool isLocalViewer)
    {
        ForwardsActions = forwardsActions;
        RefreshesRemoteSprint = refreshesRemoteSprint;
        UsesRemoteVelocity = usesRemoteVelocity;
        IsLocalViewer = isLocalViewer;
    }

    public static PlayerBallNetworkRoles Resolve(bool isSpawned, bool isServer, bool isOwner, bool isLocalHumanPlayer)
    {
        if (!isSpawned)
            return new PlayerBallNetworkRoles(false, false, false, isLocalViewer: true);

        return new PlayerBallNetworkRoles(
            forwardsActions: isLocalHumanPlayer && !isServer,
            refreshesRemoteSprint: isServer && !isOwner,
            usesRemoteVelocity: !isOwner,
            isLocalViewer: isLocalHumanPlayer);
    }
}

/// <summary>
/// NGO 경기에서 <see cref="PlayerBallHandler"/>의 공 동작을 호스트 권한 공에 연결한다.
/// 스폰 전이나 디스폰 뒤에는 오프라인과 같다.
/// </summary>
public sealed class NetworkPlayerBallLink : IPlayerBallNetwork
{
    private readonly NetworkPlayerAgent agent;
    private readonly DirectP2pMovementSync movement;

    public NetworkPlayerBallLink(NetworkPlayerAgent agent)
    {
        this.agent = agent;
        movement = agent != null ? agent.GetComponent<DirectP2pMovementSync>() : null;
    }

    private bool IsSpawned => agent != null && agent.IsSpawned;

    private PlayerBallNetworkRoles Roles => IsSpawned
        ? PlayerBallNetworkRoles.Resolve(true, agent.IsServer, agent.IsOwner, agent.IsLocalHumanPlayer)
        : PlayerBallNetworkRoles.Resolve(false, false, false, false);

    public bool ForwardsActions => Roles.ForwardsActions;
    public bool RefreshesRemoteSprint => Roles.RefreshesRemoteSprint;
    public bool IsLocalViewer => Roles.IsLocalViewer;

    public void SendAction(BallActionKind kind, Vector3 direction, uint possessionRevision)
    {
        if (IsSpawned)
            agent.RequestBallActionRpc(kind, direction, possessionRevision);
    }

    public bool TryBroadcastKick(Vector3 direction, bool shot)
    {
        if (!IsSpawned)
            return false;

        // 서버가 아니면 아무것도 보내지 않는다. 슛은 서버에서만 확정되고, 그 서버가 방송한다.
        agent.BroadcastKickPresentation(direction, shot);
        return true;
    }

    public bool TryGetRemoteVelocity(out Vector3 velocity)
    {
        if (movement != null && Roles.UsesRemoteVelocity)
        {
            velocity = movement.RemotePlanarVelocity;
            return true;
        }

        velocity = default;
        return false;
    }
}
