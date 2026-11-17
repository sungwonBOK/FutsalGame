using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class P2pGameplayTransport : MonoBehaviour, IGameplayTransport
{
    private P2pMeshController mesh;

    public static P2pGameplayTransport Current { get; private set; }
    public bool IsReady => mesh != null && mesh.IsMeshOpen;
    public bool HasRemotePeers => mesh != null && mesh.HasRemotePeers;
    public event Action<ulong, GameplayPacket> PacketReceived;

    private void Awake()
    {
        Current = this;
    }

    public void Configure(P2pMeshController mesh)
    {
        if (this.mesh != null)
        {
            this.mesh.GameplayPayloadReceived -= HandlePayloadReceived;
        }

        this.mesh = mesh;
        if (mesh != null)
        {
            mesh.GameplayPayloadReceived += HandlePayloadReceived;
        }
    }

    public bool TryBroadcast(GameplayPacket packet)
    {
        return packet.IsValid
            && IsReady
            && GameplayPacketCodec.TryEncode(packet, out byte[] frame)
            && mesh.TryBroadcastGameplay(frame);
    }

    public bool TrySendTo(ulong remotePeerId, GameplayPacket packet)
    {
        return packet.IsValid
            && IsReady
            && GameplayPacketCodec.TryEncode(packet, out byte[] frame)
            && mesh.TrySendGameplayTo(remotePeerId, frame);
    }

    private void HandlePayloadReceived(ulong senderPeerId, byte[] frame)
    {
        if (GameplayPacketCodec.TryDecode(frame, out GameplayPacket packet))
            PacketReceived?.Invoke(senderPeerId, packet);
    }

    private void OnDestroy()
    {
        Configure(null);
        if (Current == this)
            Current = null;
    }
}
