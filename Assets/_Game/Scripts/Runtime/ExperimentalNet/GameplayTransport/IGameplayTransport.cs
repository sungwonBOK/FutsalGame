using System;

public interface IGameplayTransport
{
    bool IsReady { get; }
    event Action<ulong, GameplayPacket> PacketReceived;
    bool TryBroadcast(GameplayPacket packet);
    bool TrySendTo(ulong remotePeerId, GameplayPacket packet);
}
