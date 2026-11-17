using System.Collections.Generic;
using NUnit.Framework;

public sealed class P2pMatchStartGateTests
{
    [Test]
    public void WrongSessionOrUnknownPeer_CannotReportReadiness()
    {
        HashSet<ulong> participants = new HashSet<ulong> { 1, 2 };
        Assert.That(P2pMatchStartGate.CanAcceptReadinessReport("room-a", "room-b", 2, participants), Is.False);
        Assert.That(P2pMatchStartGate.CanAcceptReadinessReport("room-a", "room-a", 3, participants), Is.False);
        Assert.That(P2pMatchStartGate.CanAcceptReadinessReport("room-a", "room-a", 2, participants), Is.True);
    }

    [Test]
    public void AnEmptyRoomIdNeverAcceptsReadiness()
    {
        Assert.That(P2pMatchStartGate.CanAcceptReadinessReport(null, null, 1, new ulong[] { 1 }), Is.False);
        Assert.That(P2pMatchStartGate.CanAcceptReadinessReport("", "", 1, new ulong[] { 1 }), Is.False);
    }
}
