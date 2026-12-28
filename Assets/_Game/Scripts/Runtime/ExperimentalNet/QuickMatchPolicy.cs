using System.Collections.Generic;

/// <summary>빠른 시작이 들어갈 방의 순서를 정한다. 곧 시작할 수 있도록 사람이 많은 방부터 고른다.</summary>
public static class QuickMatchPolicy
{
    public static List<MpsRoomDefinition> OrderCandidates(IReadOnlyList<MpsRoomDefinition> rooms)
    {
        var candidates = new List<MpsRoomDefinition>();
        if (rooms == null)
            return candidates;

        foreach (MpsRoomDefinition room in rooms)
        {
            if (room == null || room.IsPrivate || room.PlayerCount >= room.MaxPlayers)
                continue;

            int index = candidates.Count;
            while (index > 0 && candidates[index - 1].PlayerCount < room.PlayerCount)
                index--;
            candidates.Insert(index, room);
        }
        return candidates;
    }
}
