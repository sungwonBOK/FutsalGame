using System.Collections.Generic;
using NUnit.Framework;

public sealed class P2pMatchStartGateTests
{
    [Test]
    public void OneMpsParticipant_CanStartWithoutMeshOrGameReady()
    {
        Assert.That(P2pMatchStartGate.CanStart(
            isMpsSession: true,
            participants: new ulong[] { 1 },
            meshReadyParticipants: new ulong[0],
            gameReadyParticipants: new ulong[0]), Is.True);
    }

    [Test]
    public void TwoThroughSixParticipants_RequireEveryMeshAndGameReadyReport()
    {
        ulong[] participants = { 1, 2, 3 };
        Assert.That(P2pMatchStartGate.CanStart(true, participants, new ulong[] { 1, 2, 3 }, new ulong[] { 1, 2, 3 }), Is.True);
        Assert.That(P2pMatchStartGate.CanStart(true, participants, new ulong[] { 1, 2 }, new ulong[] { 1, 2, 3 }), Is.False);
        Assert.That(P2pMatchStartGate.CanStart(true, participants, new ulong[] { 1, 2, 3 }, new ulong[] { 1, 2 }), Is.False);
    }

    [Test]
    public void FailedLinkRemovingMeshReadiness_BlocksStart()
    {
        ulong[] participants = { 1, 2 };
        Assert.That(P2pMatchStartGate.CanStart(true, participants, new ulong[] { 1 }, new ulong[] { 1, 2 }), Is.False);
    }

    [Test]
    public void WrongSessionOrUnknownPeer_CannotReportReadiness()
    {
        HashSet<ulong> participants = new HashSet<ulong> { 1, 2 };
        Assert.That(P2pMatchStartGate.CanAcceptReadinessReport("room-a", "room-b", 2, participants), Is.False);
        Assert.That(P2pMatchStartGate.CanAcceptReadinessReport("room-a", "room-a", 3, participants), Is.False);
        Assert.That(P2pMatchStartGate.CanAcceptReadinessReport("room-a", "room-a", 2, participants), Is.True);
    }
}
