using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public sealed class DirectP2pCombatSyncTests
{
    [Test]
    public void InteractionRequest_UsesOnlyTheResolvedTargetPeer()
    {
        GameObject actor = new GameObject("direct-combat-test");
        try
        {
            FakeGameplayTransport transport = new FakeGameplayTransport();
            DirectP2pCombatSync sync = actor.AddComponent<DirectP2pCombatSync>();
            sync.ConfigureForTesting(transport, ownerPeerId: 3, isLocalHuman: true);

            Assert.That(sync.TrySendInteractionRequestForTesting(8, CreateMessage(P2pCombatMessageKind.InteractionRequest, 11)), Is.True);
            Assert.That(transport.TargetedPackets, Has.Count.EqualTo(1));
            Assert.That(transport.TargetedPackets[0].PeerId, Is.EqualTo(8));
            Assert.That(transport.BroadcastPackets, Is.Empty);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(actor);
        }
    }

    [Test]
    public void ActionStart_BroadcastsPresentationToTheMesh()
    {
        GameObject actor = new GameObject("direct-combat-test");
        try
        {
            FakeGameplayTransport transport = new FakeGameplayTransport();
            DirectP2pCombatSync sync = actor.AddComponent<DirectP2pCombatSync>();
            sync.ConfigureForTesting(transport, ownerPeerId: 3, isLocalHuman: true);

            Assert.That(sync.TryBroadcastForTesting(CreateMessage(P2pCombatMessageKind.ActionStart, 12)), Is.True);
            Assert.That(transport.BroadcastPackets, Has.Count.EqualTo(1));
            Assert.That(transport.BroadcastPackets[0].Type, Is.EqualTo(GameplayPacketType.Combat));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(actor);
        }
    }

    [Test]
    public void DuplicateInteractionRequest_ReusesTheOriginalResolution()
    {
        GameObject actor = new GameObject("direct-combat-test");
        try
        {
            FakeGameplayTransport transport = new FakeGameplayTransport();
            DirectP2pCombatSync sync = actor.AddComponent<DirectP2pCombatSync>();
            sync.ConfigureForTesting(transport, ownerPeerId: 8, isLocalHuman: true);
            P2pCombatMessage request = CreateMessage(P2pCombatMessageKind.InteractionRequest, 42);
            int resolverCalls = 0;

            Assert.That(sync.TryResolveIncomingForTesting(3, request, () =>
            {
                resolverCalls++;
                return P2pCombatResolution.Block;
            }), Is.True);
            Assert.That(sync.TryResolveIncomingForTesting(3, request, () =>
            {
                resolverCalls++;
                return P2pCombatResolution.Hit;
            }), Is.True);

            Assert.That(resolverCalls, Is.EqualTo(1));
            Assert.That(transport.TargetedPackets, Has.Count.EqualTo(2));
            Assert.That(Decode(transport.TargetedPackets[0].Packet).Resolution, Is.EqualTo(P2pCombatResolution.Block));
            Assert.That(Decode(transport.TargetedPackets[1].Packet).Resolution, Is.EqualTo(P2pCombatResolution.Block));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(actor);
        }
    }

    [TestCase(CombatActionKind.CrossPunch, 1)]
    [TestCase(CombatActionKind.SlideTackle, 1)]
    [TestCase(CombatActionKind.PowerStun, 2)]
    public void ANewMotion_ReplacesAPunchThatHasNotLanded(CombatActionKind next, int expectedPending)
    {
        GameObject actor = new GameObject("direct-combat-test");
        try
        {
            DirectP2pCombatSync sync = actor.AddComponent<DirectP2pCombatSync>();
            sync.ConfigureForTesting(new FakeGameplayTransport(), ownerPeerId: 3, isLocalHuman: true);

            Assert.That(sync.TryBeginLocalAction(CombatActionKind.Punch, Vector3.forward, 0.5f, 0.1f), Is.True);
            Assert.That(sync.TryBeginLocalAction(next, Vector3.forward, 0.5f, 0.1f), Is.True);

            object pending = typeof(DirectP2pCombatSync)
                .GetField("pendingActions", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(sync);
            Assert.That(((System.Collections.ICollection)pending).Count, Is.EqualTo(expectedPending));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(actor);
        }
    }

    private static P2pCombatMessage CreateMessage(P2pCombatMessageKind kind, uint actionId)
    {
        return new P2pCombatMessage(kind, actionId, 1, CombatActionKind.Punch,
            P2pCombatResolution.Hit, Vector3.zero, Vector3.forward);
    }

    private static P2pCombatMessage Decode(GameplayPacket packet)
    {
        Assert.That(P2pCombatCodec.TryDecode(packet.Payload, out P2pCombatMessage message), Is.True);
        return message;
    }

    private sealed class FakeGameplayTransport : IGameplayTransport
    {
        public bool IsReady => true;
        public List<GameplayPacket> BroadcastPackets { get; } = new List<GameplayPacket>();
        public List<(ulong PeerId, GameplayPacket Packet)> TargetedPackets { get; } = new List<(ulong, GameplayPacket)>();
        public event Action<ulong, GameplayPacket> PacketReceived;
        public bool TryBroadcast(GameplayPacket packet) { BroadcastPackets.Add(packet); return true; }
        public bool TrySendTo(ulong remotePeerId, GameplayPacket packet) { TargetedPackets.Add((remotePeerId, packet)); return true; }
    }
}
