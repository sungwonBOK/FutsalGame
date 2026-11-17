using NUnit.Framework;

public class RoomAndSignalingContractTests
{
    [TestCase(" abC123 ", "ABC123")]
    [TestCase("  ", "")]
    [TestCase("ABC 123", "")]
    [TestCase("ABC-123", "")]
    public void SessionCodes_AreNormalizedAndRejectInvalidInput(string input, string expected)
    {
        Assert.That(MpsSessionRoomService.NormalizeSessionCode(input), Is.EqualTo(expected));
    }

    [Test]
    public void MpsSessionRoomService_ImplementsRoomServiceBoundary()
    {
        Assert.That(typeof(IRoomService).IsAssignableFrom(typeof(MpsSessionRoomService)), Is.True);
    }

    [Test]
    public void RoomService_DoesNotExposeDedicatedPlayerCountTestRoomActions()
    {
        Assert.That(typeof(IRoomService).GetMethod("CreatePlayerCountTestRoomAsync"), Is.Null);
        Assert.That(typeof(IRoomService).GetMethod("FindPlayerCountTestRoomAsync"), Is.Null);
        Assert.That(typeof(IRoomService).GetMethod("JoinPlayerCountTestRoomAsync"), Is.Null);
    }

    [Test]
    public void NgoPeerSignalTransport_ImplementsNewSetupSignalBoundary()
    {
        Assert.That(typeof(IPeerSignalTransport).IsAssignableFrom(typeof(NgoPeerSignalTransport)), Is.True);
    }
}
