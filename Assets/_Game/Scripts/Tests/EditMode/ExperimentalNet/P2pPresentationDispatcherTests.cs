using NUnit.Framework;
using UnityEngine;

public sealed class P2pPresentationDispatcherTests
{
    [Test]
    public void SameActionId_IsPresentedOnlyOnce()
    {
        GameObject actor = new GameObject("P2pPresentationDispatcherTests");
        try
        {
            P2pPresentationDispatcher dispatcher = actor.AddComponent<P2pPresentationDispatcher>();
            P2pPresentationRequest request = new P2pPresentationRequest(
                actionId: 42,
                action: P2pPresentationAction.Punch,
                attackerOrigin: Vector3.zero);

            Assert.That(dispatcher.TryPresent(request), Is.True);
            Assert.That(dispatcher.TryPresent(request), Is.False);
        }
        finally
        {
            Object.DestroyImmediate(actor);
        }
    }

    [Test]
    public void ABlockNumberedByTheAttacker_DoesNotHideTheDefendersOwnActionWithTheSameNumber()
    {
        GameObject actor = new GameObject("P2pPresentationDispatcherTests");
        try
        {
            P2pPresentationDispatcher dispatcher = actor.AddComponent<P2pPresentationDispatcher>();
            P2pPresentationRequest block = new P2pPresentationRequest(7, P2pPresentationAction.Block, Vector3.zero);

            Assert.That(dispatcher.TryPresent(block), Is.True);
            Assert.That(dispatcher.TryPresent(block), Is.False);
            Assert.That(dispatcher.TryPresent(new P2pPresentationRequest(7, P2pPresentationAction.Punch, Vector3.zero)), Is.True);
        }
        finally
        {
            Object.DestroyImmediate(actor);
        }
    }

    [Test]
    public void ResolvedAction_IgnoresLateCancel()
    {
        GameObject actor = new GameObject("P2pPresentationDispatcherTests");
        try
        {
            P2pPresentationDispatcher dispatcher = actor.AddComponent<P2pPresentationDispatcher>();
            P2pPresentationRequest request = new P2pPresentationRequest(
                actionId: 43,
                action: P2pPresentationAction.CrossPunch,
                attackerOrigin: Vector3.zero);

            Assert.That(dispatcher.TryPresent(request), Is.True);
            dispatcher.MarkResolved(request.ActionId);

            Assert.That(dispatcher.TryCancel(request.ActionId), Is.False);
        }
        finally
        {
            Object.DestroyImmediate(actor);
        }
    }

    [Test]
    public void PunchProfile_IsLocalAndCanFakeBeforeCommit()
    {
        P2pPresentationProfile profile = P2pPresentationProfiles.Get(P2pPresentationAction.Punch);

        Assert.That(profile.ClipStartOffset, Is.EqualTo(0f));
        Assert.That(profile.CanFake, Is.True);
    }

    [Test]
    public void ExistingP2pActions_MapToTheGameplayVisiblePresentationActions()
    {
        Assert.That(P2pPresentationRouting.FromCombat(CombatActionKind.Punch), Is.EqualTo(P2pPresentationAction.Punch));
        Assert.That(P2pPresentationRouting.FromCombat(CombatActionKind.CrossPunch), Is.EqualTo(P2pPresentationAction.CrossPunch));
        Assert.That(P2pPresentationRouting.FromCombat(CombatActionKind.SlideTackle), Is.EqualTo(P2pPresentationAction.Tackle));
        Assert.That(P2pPresentationRouting.FromCombat(CombatActionKind.Grab), Is.EqualTo(P2pPresentationAction.Grab));
    }

    [TestCase(P2pPresentationAction.Punch, CharacterActionPose.Punch)]
    [TestCase(P2pPresentationAction.CrossPunch, CharacterActionPose.CrossPunch)]
    [TestCase(P2pPresentationAction.Tackle, CharacterActionPose.Tackle)]
    [TestCase(P2pPresentationAction.Grab, CharacterActionPose.Grab)]
    [TestCase(P2pPresentationAction.Block, CharacterActionPose.Block)]
    public void EveryP2pPresentationAction_MapsToTheMatchingCharacterPose(P2pPresentationAction action, CharacterActionPose expected)
    {
        Assert.That(P2pPresentationRouting.TryGetPose(action, out CharacterActionPose pose), Is.True);
        Assert.That(pose, Is.EqualTo(expected));
    }

    [Test]
    public void UnknownP2pPresentationAction_HasNoCharacterPose()
    {
        // 손상되거나 새 버전 패킷의 값은 재생하지 않는다.
        Assert.That(P2pPresentationRouting.TryGetPose((P2pPresentationAction)200, out _), Is.False);
    }

    [Test]
    public void CombatCancel_UsesTheExistingFixedSizeCombatMessage()
    {
        P2pCombatMessage cancel = new P2pCombatMessage(
            P2pCombatMessageKind.ActionCancel,
            actionId: 44,
            sequence: 3,
            CombatActionKind.Punch,
            P2pCombatResolution.Hit,
            Vector3.zero,
            Vector3.forward);

        Assert.That(P2pCombatCodec.TryEncode(cancel, out byte[] payload), Is.True);
        Assert.That(payload, Has.Length.EqualTo(P2pCombatCodec.PacketSize));
        Assert.That(P2pCombatCodec.TryDecode(payload, out P2pCombatMessage decoded), Is.True);
        Assert.That(decoded.Kind, Is.EqualTo(P2pCombatMessageKind.ActionCancel));
        Assert.That(decoded.ActionId, Is.EqualTo(44));
    }
}
