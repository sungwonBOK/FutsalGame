using System.Collections.Generic;

/// <summary>Pure match-start and readiness-report policy for the direct mesh.</summary>
public static class P2pMatchStartGate
{
    public static bool CanStart(
        bool isMpsSession,
        IEnumerable<ulong> participants,
        IEnumerable<ulong> meshReadyParticipants,
        IEnumerable<ulong> gameReadyParticipants)
    {
        int participantCount = Count(participants);
        if (!isMpsSession || participantCount < 1 || participantCount > MpsRoomDefinition.MaximumPlayers)
            return false;
        if (participantCount == 1)
            return true;

        return ContainsAll(participants, meshReadyParticipants)
            && ContainsAll(participants, gameReadyParticipants);
    }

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

    private static bool ContainsAll(IEnumerable<ulong> expected, IEnumerable<ulong> actual)
    {
        if (expected == null || actual == null)
            return false;
        foreach (ulong peerId in expected)
            if (!Contains(actual, peerId))
                return false;
        return true;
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

    private static int Count(IEnumerable<ulong> ids)
    {
        int count = 0;
        if (ids != null)
            foreach (ulong ignored in ids)
                count++;
        return count;
    }
}
