/// <summary>대기실과 경기 소개가 함께 쓰는 선수 표시 이름.</summary>
internal static class PregameRosterNames
{
    public static string Describe(LobbyController lobby, TeamSlot slot)
    {
        if (slot.type == Occupant.AI)
            return "AI";
        string name = lobby.GetPlayerName(slot.clientId);
        return name.Length > 0 ? name : "선수 " + slot.clientId;
    }
}
