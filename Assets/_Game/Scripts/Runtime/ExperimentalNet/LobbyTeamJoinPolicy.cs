using System.Collections.Generic;

public static class LobbyTeamJoinPolicy
{
    public static int FindFirstEmptySlot(IReadOnlyList<TeamSlot> slots, byte team)
    {
        if (slots == null || team > 1)
            return -1;

        for (int index = 0; index < slots.Count; index++)
        {
            TeamSlot slot = slots[index];
            if (slot.team == team && slot.type == Occupant.Empty)
                return index;
        }

        return -1;
    }

    /// <summary>새로 들어온 사람을 넣을 칸. 사람이 적은 팀을 고르고, 같으면 BLUE를 고른다. 빈칸이 없으면 AI 자리를 넘겨받는다.</summary>
    public static int FindBalancedSlot(IReadOnlyList<TeamSlot> slots)
    {
        if (slots == null)
            return -1;

        int blueHumans = 0;
        int redHumans = 0;
        for (int index = 0; index < slots.Count; index++)
        {
            if (slots[index].type != Occupant.Human)
                continue;
            if (slots[index].team == 0) blueHumans++;
            else redHumans++;
        }

        byte preferred = redHumans < blueHumans ? (byte)1 : (byte)0;
        int slot = FindFirstEmptySlot(slots, preferred);
        if (slot < 0) slot = FindFirstEmptySlot(slots, (byte)(1 - preferred));
        if (slot < 0) slot = FindFirstSlot(slots, preferred, Occupant.AI);
        if (slot < 0) slot = FindFirstSlot(slots, (byte)(1 - preferred), Occupant.AI);
        return slot;
    }

    private static int FindFirstSlot(IReadOnlyList<TeamSlot> slots, byte team, Occupant type)
    {
        for (int index = 0; index < slots.Count; index++)
            if (slots[index].team == team && slots[index].type == type)
                return index;
        return -1;
    }
}
