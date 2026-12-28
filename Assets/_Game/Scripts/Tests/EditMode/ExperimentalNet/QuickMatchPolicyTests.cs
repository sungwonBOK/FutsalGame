using System.Linq;
using NUnit.Framework;

public sealed class QuickMatchPolicyTests
{
    [Test]
    public void FullerRoomsComeFirstAndTiesKeepTheirOrder()
    {
        MpsRoomDefinition[] rooms = { Room("a", 1), Room("b", 4), Room("c", 1), Room("d", 5) };

        Assert.That(QuickMatchPolicy.OrderCandidates(rooms).Select(room => room.Id), Is.EqualTo(new[] { "d", "b", "a", "c" }));
    }

    [Test]
    public void FullPrivateAndMissingRoomsAreSkipped()
    {
        MpsRoomDefinition[] rooms = { Room("full", 6), Room("private", 2, isPrivate: true), null, Room("open", 2) };

        Assert.That(QuickMatchPolicy.OrderCandidates(rooms).Select(room => room.Id), Is.EqualTo(new[] { "open" }));
        Assert.That(QuickMatchPolicy.OrderCandidates(null), Is.Empty);
    }

    private static MpsRoomDefinition Room(string id, int players, bool isPrivate = false) =>
        MpsRoomDefinition.ForRemote(id, id, 6, players, isPrivate, "build");
}
