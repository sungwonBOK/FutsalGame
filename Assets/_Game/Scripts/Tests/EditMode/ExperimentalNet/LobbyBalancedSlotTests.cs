using NUnit.Framework;

public sealed class LobbyBalancedSlotTests
{
    [Test]
    public void NewPlayersGoToTheTeamWithFewerPeopleAndBlueWinsTies()
    {
        Assert.That(LobbyTeamJoinPolicy.FindBalancedSlot(Slots("E", "E", "E", "E")), Is.EqualTo(0));
        Assert.That(LobbyTeamJoinPolicy.FindBalancedSlot(Slots("H", "E", "E", "E")), Is.EqualTo(2));
        Assert.That(LobbyTeamJoinPolicy.FindBalancedSlot(Slots("H", "E", "H", "E")), Is.EqualTo(1));
    }

    [Test]
    public void AnEmptySlotIsUsedBeforeReplacingAnAi()
    {
        Assert.That(LobbyTeamJoinPolicy.FindBalancedSlot(Slots("H", "E", "A", "A")), Is.EqualTo(1));
        Assert.That(LobbyTeamJoinPolicy.FindBalancedSlot(Slots("H", "A", "A", "A")), Is.EqualTo(2));
    }

    [Test]
    public void ARoomFullOfPeopleHasNoSlot()
    {
        Assert.That(LobbyTeamJoinPolicy.FindBalancedSlot(Slots("H", "H", "H", "H")), Is.EqualTo(-1));
        Assert.That(LobbyTeamJoinPolicy.FindBalancedSlot(null), Is.EqualTo(-1));
    }

    private static TeamSlot[] Slots(string blue1, string blue2, string red1, string red2)
    {
        string[] types = { blue1, blue2, red1, red2 };
        var slots = new TeamSlot[4];
        for (int i = 0; i < slots.Length; i++)
            slots[i] = new TeamSlot
            {
                team = (byte)(i / 2),
                type = types[i] == "H" ? Occupant.Human : types[i] == "A" ? Occupant.AI : Occupant.Empty
            };
        return slots;
    }
}
