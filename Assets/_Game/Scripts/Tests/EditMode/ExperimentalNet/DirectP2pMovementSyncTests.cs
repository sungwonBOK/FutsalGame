using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class DirectP2pMovementSyncTests
{
    [Test]
    public void LocalHuman_EmitsMovementSnapshotsAtFiftyHzEvenWhenFramesDoNotLineUp()
    {
        GameObject gameObject = new GameObject("movement-test");
        try
        {
            FakeGameplayTransport transport = new FakeGameplayTransport();
            DirectP2pMovementSync sync = gameObject.AddComponent<DirectP2pMovementSync>();
            sync.ConfigureForTesting(transport, ownerPeerId: 3, isLocalHuman: true);

            Assert.That(sync.TickLocalForTesting(0f, new Vector3(1f, 0f, 2f), 30f), Is.True);
            Assert.That(sync.TickLocalForTesting(0.01f, new Vector3(2f, 0f, 2f), 40f), Is.False);
            Assert.That(sync.TickLocalForTesting(0.02f, new Vector3(3f, 0f, 2f), 50f), Is.True);
            Assert.That(transport.BroadcastPackets, Has.Count.EqualTo(2));
            for (int frame = 1; frame <= 60; frame++)
                sync.TickLocalForTesting(0.02f + frame / 60f, Vector3.zero, 0f);
            Assert.That(transport.BroadcastPackets, Has.Count.InRange(50, 53));
            Assert.That(transport.BroadcastPackets[0].Type, Is.EqualTo(GameplayPacketType.MovementSnapshot));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(gameObject);
        }
    }

    [Test]
    public void RemoteHuman_AcceptsOnlyItsOwnerPeerAndUsesExistingSnapshotBuffer()
    {
        GameObject gameObject = new GameObject("movement-test");
        try
        {
            FakeGameplayTransport transport = new FakeGameplayTransport();
            DirectP2pMovementSync sync = gameObject.AddComponent<DirectP2pMovementSync>();
            sync.ConfigureForTesting(transport, ownerPeerId: 8, isLocalHuman: false);
            Assert.That(P2pSnapshotCodec.TryEncode(new P2pPlayerSnapshot(4, new Vector3(5f, 0f, 6f), 90f), out byte[] payload), Is.True);
            GameplayPacket packet = new GameplayPacket(GameplayPacketType.MovementSnapshot, payload);

            transport.RaisePacket(7, packet);
            Assert.That(sync.RemoteSnapshots.HasSnapshot, Is.False);
            transport.RaisePacket(8, packet);

            Assert.That(sync.RemoteSnapshots.HasSnapshot, Is.True);
            Assert.That(sync.RemoteSnapshots.Latest.Position, Is.EqualTo(new Vector3(5f, 0f, 6f)));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(gameObject);
        }
    }

    [Test]
    public void AnAiOwnedByTheHost_IgnoresTheHostPlayersMovement()
    {
        GameObject gameObject = new GameObject("movement-test");
        try
        {
            FakeGameplayTransport transport = new FakeGameplayTransport();
            const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
            // 테스트 어셈블리는 Netcode를 참조하지 않으므로 이름으로 찾는다.
            Type agentType = typeof(DirectP2pMovementSync).Assembly.GetType("NetworkPlayerAgent", throwOnError: true);
            Component agent = gameObject.AddComponent(agentType);
            object controlledByAI = agentType.GetField("controlledByAI", Private).GetValue(agent);
            controlledByAI.GetType().GetProperty("Value").SetValue(controlledByAI, true);
            DirectP2pMovementSync sync = gameObject.AddComponent<DirectP2pMovementSync>();
            typeof(DirectP2pMovementSync).GetField("playerAgent", Private).SetValue(sync, agent);
            sync.ConfigureForTesting(transport, ownerPeerId: 0, isLocalHuman: false);
            Assert.That(P2pSnapshotCodec.TryEncode(new P2pPlayerSnapshot(4, new Vector3(5f, 0f, 6f), 90f), out byte[] payload), Is.True);

            transport.RaisePacket(0, new GameplayPacket(GameplayPacketType.MovementSnapshot, payload));

            Assert.That(sync.RemoteSnapshots.HasSnapshot, Is.False);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(gameObject);
        }
    }

    private sealed class FakeGameplayTransport : IGameplayTransport
    {
        public bool IsReady => true;
        public List<GameplayPacket> BroadcastPackets { get; } = new List<GameplayPacket>();
        public event Action<ulong, GameplayPacket> PacketReceived;
        public bool TryBroadcast(GameplayPacket packet) { BroadcastPackets.Add(packet); return true; }
        public bool TrySendTo(ulong remotePeerId, GameplayPacket packet) => true;
        public void RaisePacket(ulong senderId, GameplayPacket packet) => PacketReceived?.Invoke(senderId, packet);
    }
}
