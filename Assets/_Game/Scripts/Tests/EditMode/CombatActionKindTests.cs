using NUnit.Framework;
using UnityEngine;

public class CombatActionKindTests
{
    // NGO RPC와 직접 P2P 패킷이 이 byte 값을 그대로 보낸다. 값이 바뀌면 빌드 간 호환이 깨진다.
    [TestCase(CombatActionKind.Punch, 0)]
    [TestCase(CombatActionKind.SlideTackle, 1)]
    [TestCase(CombatActionKind.CrossPunch, 2)]
    [TestCase(CombatActionKind.PowerStun, 3)]
    [TestCase(CombatActionKind.Grab, 4)]
    public void WireValuesNeverChange(CombatActionKind kind, int expected)
    {
        Assert.That((byte)kind, Is.EqualTo(expected));
    }

    [TestCase(CombatActionKind.Punch)]
    [TestCase(CombatActionKind.SlideTackle)]
    [TestCase(CombatActionKind.CrossPunch)]
    [TestCase(CombatActionKind.PowerStun)]
    [TestCase(CombatActionKind.Grab)]
    public void DirectP2pPacketsRoundTripEveryActionKind(CombatActionKind kind)
    {
        P2pCombatMessage source = new P2pCombatMessage(
            P2pCombatMessageKind.InteractionRequest,
            actionId: 44,
            sequence: 7,
            actionKind: kind,
            resolution: P2pCombatResolution.Hit,
            origin: new Vector3(1f, 0f, 2f),
            direction: Vector3.forward);

        Assert.That(P2pCombatCodec.TryEncode(source, out byte[] payload), Is.True);
        Assert.That(P2pCombatCodec.TryDecode(payload, out P2pCombatMessage decoded), Is.True);
        Assert.That(decoded.ActionKind, Is.EqualTo(kind));
    }

    [Test]
    public void DirectP2pPacketsRejectAnUnknownActionKind()
    {
        P2pCombatMessage source = new P2pCombatMessage(
            P2pCombatMessageKind.InteractionRequest, 1, 1, CombatActionKind.Punch,
            P2pCombatResolution.Hit, Vector3.zero, Vector3.forward);
        Assert.That(P2pCombatCodec.TryEncode(source, out byte[] payload), Is.True);

        payload[8] = 5;

        Assert.That(P2pCombatCodec.TryDecode(payload, out _), Is.False);
    }
}
