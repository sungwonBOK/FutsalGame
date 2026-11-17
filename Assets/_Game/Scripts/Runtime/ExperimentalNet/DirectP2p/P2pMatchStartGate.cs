using System.Collections.Generic;

/// <summary>
/// 직접 메시 준비 보고를 받아들일지 정하는 순수 규칙.
/// 경기 시작 조건은 <see cref="LobbyStartGate"/>가 맡는다.
/// </summary>
public static class P2pMatchStartGate
{
    public static bool CanAcceptReadinessReport(
        string activeRoomId,
        string reportRoomId,
        ulong senderPeerId,
        IEnumerable<ulong> participants)
    {
        return !string.IsNullOrWhiteSpace(activeRoomId)
            && activeRoomId == reportRoomId
            && Contains(participants, senderPeerId);
    }

    private static bool Contains(IEnumerable<ulong> ids, ulong peerId)
    {
        if (ids == null)
            return false;
        foreach (ulong id in ids)
            if (id == peerId)
                return true;
        return false;
    }
}
