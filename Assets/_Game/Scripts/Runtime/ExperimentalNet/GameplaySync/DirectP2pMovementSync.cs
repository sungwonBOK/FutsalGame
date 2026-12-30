using UnityEngine;
using Unity.Netcode.Components;

[DisallowMultipleComponent]
public sealed class DirectP2pMovementSync : MonoBehaviour
{
    private const float SnapshotIntervalSeconds = 1f / 50f;

    private readonly P2pRemoteSnapshotBuffer remoteSnapshots = new P2pRemoteSnapshotBuffer();
    private IGameplayTransport transport;
    private NetworkPlayerAgent playerAgent;
    private ClientNetworkTransform ngoTransform;
    private Rigidbody body;
    private ulong ownerPeerId;
    private bool isLocalHuman;
    private bool testingConfigured;
    private ushort nextSequence;
    private float nextSnapshotAt;
    private float latestReceivedAt;
    private Vector3 remotePlanarVelocity;

    public P2pRemoteSnapshotBuffer RemoteSnapshots => remoteSnapshots;
    public Vector3 RemotePlanarVelocity => remotePlanarVelocity;

    /// <summary>AI는 방장 소유라 방장과 번호가 같다. 방장의 이동 정보를 AI에 적용하지 않게 구분한다.</summary>
    private bool IsAI => playerAgent != null && playerAgent.IsAIControlled;

    private void Awake()
    {
        playerAgent = GetComponent<NetworkPlayerAgent>();
        ngoTransform = GetComponent<ClientNetworkTransform>();
        body = GetComponent<Rigidbody>();
    }

    private void Update()
    {
        if (!testingConfigured)
        {
            if (transport != P2pGameplayTransport.Current)
                ConfigureTransport(P2pGameplayTransport.Current);
            ownerPeerId = playerAgent != null ? playerAgent.OwnerClientId : 0;
            isLocalHuman = playerAgent != null && playerAgent.IsLocalHumanPlayer;
        }

        bool useDirect = transport != null && transport.IsReady && playerAgent != null && playerAgent.IsSpawned
            && (isLocalHuman || (!playerAgent.IsOwner && !IsAI));
        if (ngoTransform != null)
            ngoTransform.enabled = !useDirect;

        if (useDirect && isLocalHuman)
            TickLocalForTesting(Time.time, transform.position, transform.eulerAngles.y,
                body != null ? body.linearVelocity : Vector3.zero);
    }

    private void FixedUpdate()
    {
        if (testingConfigured || transport == null || !transport.IsReady || isLocalHuman || IsAI || !remoteSnapshots.HasSnapshot)
        {
            remotePlanarVelocity = Vector3.zero;
            return;
        }

        Vector3 previous = transform.position;
        P2pSnapshotPresentation.Step(previous, transform.eulerAngles.y, remoteSnapshots.Latest,
            Time.time - latestReceivedAt, Time.fixedDeltaTime, out Vector3 position, out float yawDegrees);
        Vector3 displacement = position - previous;
        displacement.y = 0f;
        remotePlanarVelocity = displacement / Time.fixedDeltaTime;
        Quaternion rotation = Quaternion.Euler(0f, yawDegrees, 0f);
        if (body != null && !body.isKinematic)
        {
            body.MovePosition(position);
            body.MoveRotation(rotation);
        }
        else
        {
            transform.SetPositionAndRotation(position, rotation);
        }
    }

    public void ConfigureForTesting(IGameplayTransport transport, ulong ownerPeerId, bool isLocalHuman)
    {
        testingConfigured = true;
        this.ownerPeerId = ownerPeerId;
        this.isLocalHuman = isLocalHuman;
        ConfigureTransport(transport);
    }

    public bool TickLocalForTesting(float nowSeconds, Vector3 position, float yawDegrees, Vector3 velocity = default)
    {
        if (!isLocalHuman || transport == null || !transport.IsReady || nowSeconds < nextSnapshotAt)
            return false;

        // 프레임 간격과 맞지 않아도 평균 간격이 유지되게 예정 시각에서 이어 센다.
        nextSnapshotAt = Mathf.Max(nextSnapshotAt + SnapshotIntervalSeconds, nowSeconds);
        if (!P2pSnapshotCodec.TryEncode(new P2pPlayerSnapshot(nextSequence++, position, yawDegrees, velocity), out byte[] payload))
            return false;

        return transport.TryBroadcast(new GameplayPacket(GameplayPacketType.MovementSnapshot, payload));
    }

    private void ConfigureTransport(IGameplayTransport nextTransport)
    {
        if (transport == nextTransport)
            return;
        if (transport != null)
            transport.PacketReceived -= HandlePacketReceived;
        transport = nextTransport;
        remoteSnapshots.Clear();
        remotePlanarVelocity = Vector3.zero;
        if (transport != null)
            transport.PacketReceived += HandlePacketReceived;
    }

    private void HandlePacketReceived(ulong senderPeerId, GameplayPacket packet)
    {
        if (isLocalHuman || IsAI || senderPeerId != ownerPeerId || packet.Type != GameplayPacketType.MovementSnapshot
            || !P2pSnapshotCodec.TryDecode(packet.Payload, out P2pPlayerSnapshot snapshot))
            return;

        if (remoteSnapshots.TryAccept(snapshot))
            latestReceivedAt = Time.time;
    }

    private void OnDisable()
    {
        ConfigureTransport(null);
        if (ngoTransform != null)
            ngoTransform.enabled = true;
    }
}
