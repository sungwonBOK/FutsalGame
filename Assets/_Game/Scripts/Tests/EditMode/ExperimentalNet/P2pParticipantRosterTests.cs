using System.Collections.Generic;
using NUnit.Framework;

public sealed class P2pParticipantRosterTests
{
    [Test]
    public void ConnectedClientsThatFinishedSignalingRegistrationBecomeParticipantsInSortedOrder()
    {
        List<ulong> remove = new List<ulong>();
        List<ulong> add = new List<ulong>();

        P2pParticipantRoster.Plan(
            current: new ulong[] { 0 },
            connectedSorted: new ulong[] { 0, 1, 2, 3 },
            signalingReady: new HashSet<ulong> { 0, 3, 1 },
            remove, add);

        Assert.That(remove, Is.Empty);
        Assert.That(add, Is.EqualTo(new ulong[] { 1, 3 }));
    }

    [Test]
    public void DisconnectedOrUnregisteredParticipantsAreRemoved()
    {
        List<ulong> remove = new List<ulong>();
        List<ulong> add = new List<ulong>();

        P2pParticipantRoster.Plan(
            current: new ulong[] { 0, 1, 2 },
            connectedSorted: new ulong[] { 0, 2 },
            signalingReady: new HashSet<ulong> { 0, 1 },
            remove, add);

        Assert.That(remove, Is.EquivalentTo(new ulong[] { 1, 2 }));
        Assert.That(add, Is.Empty);
    }

    [Test]
    public void ReadyFlagsOfPlayersWhoLeftTheRosterAreDropped()
    {
        List<ulong> remove = new List<ulong>();

        P2pParticipantRoster.RetainOnly(
            flags: new ulong[] { 0, 1, 2 },
            participants: new ulong[] { 0, 2 },
            remove);

        Assert.That(remove, Is.EqualTo(new ulong[] { 1 }));
    }

    [Test]
    public void PlanningClearsResultListsFromAPreviousCall()
    {
        List<ulong> remove = new List<ulong> { 9 };
        List<ulong> add = new List<ulong> { 9 };

        P2pParticipantRoster.Plan(new ulong[0], new ulong[0], new HashSet<ulong>(), remove, add);

        Assert.That(remove, Is.Empty);
        Assert.That(add, Is.Empty);
    }

    [Test]
    public void EveryParticipantMustBeFlaggedForTheRosterToBeReady()
    {
        ulong[] participants = { 1, 2, 3 };

        Assert.That(P2pParticipantRoster.AllFlagged(participants, new ulong[] { 3, 1, 2 }), Is.True);
        Assert.That(P2pParticipantRoster.AllFlagged(participants, new ulong[] { 1, 2 }), Is.False);
        Assert.That(P2pParticipantRoster.AllFlagged(new ulong[0], new ulong[0]), Is.True);
    }

    [Test]
    public void TheMeshIsConfiguredOnlyWhileTheRoomIsLive()
    {
        Assert.That(P2pParticipantRoster.CanConfigureMesh(true, "room-a", isListening: true, shutdownInProgress: false), Is.True);
    }

    [TestCase(false, "room-a", true, false)]
    [TestCase(true, null, true, false)]
    [TestCase(true, "", true, false)]
    [TestCase(true, "   ", true, false)]
    [TestCase(true, "room-a", false, false)]
    [TestCase(true, "room-a", true, true)]
    public void TheMeshIsNotConfiguredWhileLeavingTheRoom(bool hasMesh, string roomId, bool isListening, bool shutdownInProgress)
    {
        // 방을 나갈 때 방 ID가 비워지고 네트워크가 꺼지는 사이에 참가자 목록이 바뀌어도 예외가 나면 안 된다.
        Assert.That(P2pParticipantRoster.CanConfigureMesh(hasMesh, roomId, isListening, shutdownInProgress), Is.False);
    }
}
