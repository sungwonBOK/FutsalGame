using NUnit.Framework;
using UnityEngine;

public sealed class P2pCombatProtocolTests
{
    [Test]
    public void Codec_RoundTripsPowerStunInteraction()
    {
        CombatActionKind powerStun = CombatActionKind.PowerStun;
        P2pCombatMessage source = new P2pCombatMessage(
            P2pCombatMessageKind.InteractionRequest,
            actionId: 44,
            sequence: 7,
            actionKind: powerStun,
            resolution: P2pCombatResolution.Hit,
            origin: new Vector3(1f, 0f, 2f),
            direction: Vector3.forward);

        Assert.That(P2pCombatCodec.TryEncode(source, out byte[] payload), Is.True);
        Assert.That(P2pCombatCodec.TryDecode(payload, out P2pCombatMessage decoded), Is.True);
        Assert.That(decoded.ActionKind, Is.EqualTo(powerStun));
        Assert.That(decoded.ActionId, Is.EqualTo(44));
    }

    [Test]
    public void GrabStart_CarriesTheAttackerSoBystandersPickTheRightPair()
    {
        P2pCombatMessage source = CreateGrab(P2pCombatMessageKind.GrabStarted, attackerId: ulong.MaxValue - 1);

        Assert.That(P2pCombatCodec.TryEncode(source, out byte[] payload), Is.True);
        Assert.That(P2pCombatCodec.TryDecode(payload, out P2pCombatMessage decoded), Is.True);

        Assert.That(P2pGrabPolicy.GetHolder(decoded, senderPeerId: 2), Is.EqualTo(ulong.MaxValue - 1));
    }

    [Test]
    public void GrabRelease_BelongsToTheSender()
    {
        Assert.That(P2pGrabPolicy.GetHolder(CreateGrab(P2pCombatMessageKind.GrabReleased, attackerId: 0), senderPeerId: 2),
            Is.EqualTo(2));
    }

    [Test]
    public void Codec_RejectsAnOlderVersion()
    {
        Assert.That(P2pCombatCodec.TryEncode(CreateGrab(P2pCombatMessageKind.GrabStarted, 1), out byte[] payload), Is.True);
        payload[0]--;

        Assert.That(P2pCombatCodec.TryDecode(payload, out _), Is.False);
    }

    private static P2pCombatMessage CreateGrab(P2pCombatMessageKind kind, ulong attackerId) =>
        new P2pCombatMessage(kind, 5, 1, CombatActionKind.Grab, P2pCombatResolution.Hit, Vector3.zero, Vector3.forward, attackerId);
}
