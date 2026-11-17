using System;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

/// <summary>
/// 공을 호스트(서버) 권한으로 만든다.
///
/// 공은 누가 잡느냐에 따라 물리 상태가 통째로 바뀌고(소유 중엔 kinematic, 놓으면 물리 복귀),
/// 각자 클라이언트가 "가까우니 내가 잡았다"를 따로 판단하면 서로 다른 사람이 동시에 공을 갖게 된다.
/// 그래서 공에 관한 판단은 전부 서버에서만 하고, 클라이언트는 결과만 받는다.
///  - 위치/회전: NetworkTransform이 서버 기준으로 복제
///  - 누가 갖고 있는지: 이 컴포넌트가 NetworkVariable로 복제
///
/// 클라이언트에서 공을 바꾸려는 시도는 BallController 쪽에서 전부 막는다(스폰 때 IBallNetwork로 주입).
/// 오프라인(싱글) 플레이에서는 네트워크가 없으므로 모든 권한이 로컬에 있다.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(BallController))]
public class NetworkBall : NetworkBehaviour, IBallNetwork
{
    /// <summary>씬에 있는 공의 네트워크 계층. 오프라인 플레이에서는 스폰되지 않는다.</summary>
    public static NetworkBall Instance { get; private set; }

    /// <summary>
    /// 지금 이 프로세스가 공 상태를 바꿔도 되는지.
    /// 오프라인이면 항상 true, 온라인이면 서버(호스트)만 true.
    /// </summary>
    public static bool LocalHasAuthority =>
        Instance == null || !Instance.IsSpawned || Instance.IsServer;

    private struct PossessionState : INetworkSerializable, IEquatable<PossessionState>
    {
        public ulong OwnerId;
        public uint Revision;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref OwnerId);
            serializer.SerializeValue(ref Revision);
        }

        public bool Equals(PossessionState other) => OwnerId == other.OwnerId && Revision == other.Revision;
    }

    private readonly NetworkVariable<PossessionState> possession = new NetworkVariable<PossessionState>();

    private BallController ball;
    private NetworkTransform networkTransform;

    private void Awake()
    {
        ball = GetComponent<BallController>();
        networkTransform = GetComponent<NetworkTransform>();
        if (networkTransform != null)
            networkTransform.UseUnreliableDeltas = true;
        Instance = this;
    }

    // NetworkBehaviour의 OnDestroy는 내부 정리를 하므로 반드시 이어서 호출해야 한다.
    public override void OnDestroy()
    {
        if (Instance == this) Instance = null;
        base.OnDestroy();
    }

    bool IBallNetwork.HasAuthority => !IsSpawned || IsServer;

    void IBallNetwork.PublishOwner(BallController source) => ServerPublishOwner(source);

    void IBallNetwork.Teleport(Vector3 position, Quaternion rotation) => ServerTeleport(ball, position, rotation);

    public override void OnNetworkSpawn()
    {
        ball.SetNetwork(this);
        if (IsServer)
            ServerPublishOwner(ball);
        else
        {
            possession.OnValueChanged += HandlePossessionChanged;
            ApplyReplicatedPossession(possession.Value);
        }
    }

    public override void OnNetworkDespawn()
    {
        possession.OnValueChanged -= HandlePossessionChanged;
        ball.MirrorOwner(null, ball.PossessionRevision);
        ball.SetNetwork(null);
    }

    private void LateUpdate()
    {
        // Ball and player objects can be spawned in different orders during synchronization.
        if (IsSpawned && !IsServer && possession.Value.OwnerId != 0 && ball.CurrentOwner == null)
            ApplyReplicatedPossession(possession.Value);
    }

    public void ServerPublishOwner(BallController source)
    {
        if (!IsServer || !IsSpawned || source != ball) return;

        possession.Value = new PossessionState
        {
            OwnerId = ResolveObjectId(source.CurrentOwner),
            Revision = source.PossessionRevision
        };
    }

    public void ServerTeleport(BallController source, Vector3 position, Quaternion rotation)
    {
        if (IsServer && IsSpawned && source == ball && networkTransform != null)
            networkTransform.Teleport(position, rotation, transform.localScale);
    }

    private static ulong ResolveObjectId(PlayerBallHandler owner)
    {
        if (owner == null) return 0;

        NetworkObject netObject = owner.GetComponentInParent<NetworkObject>();
        return netObject != null && netObject.IsSpawned ? netObject.NetworkObjectId : 0;
    }

    private void HandlePossessionChanged(PossessionState previous, PossessionState current) =>
        ApplyReplicatedPossession(current);

    private void ApplyReplicatedPossession(PossessionState current)
    {
        ball.MirrorOwner(FindHandler(current.OwnerId), current.Revision);
    }

    private static PlayerBallHandler FindHandler(ulong objectId)
    {
        if (objectId == 0 || NetworkManager.Singleton == null)
            return null;

        return NetworkManager.Singleton.SpawnManager.SpawnedObjects
                   .TryGetValue(objectId, out NetworkObject netObject) && netObject != null
            ? netObject.GetComponent<PlayerBallHandler>()
            : null;
    }
}
