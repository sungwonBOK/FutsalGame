using System.Collections.Generic;

/// <summary>
/// 직접 P2P 참가자 목록 규칙. 접속 중이면서 신호 등록을 마친 클라이언트만 참가자이고,
/// 목록에서 빠진 사람의 준비 표시는 지운다. NetworkList 조작 없이 계산만 한다.
/// </summary>
public static class P2pParticipantRoster
{
    /// <summary>현재 참가자 목록을 맞추기 위해 뺄 id와 (정렬 순서대로) 더할 id를 계산한다.</summary>
    public static void Plan(
        IReadOnlyList<ulong> current,
        IReadOnlyList<ulong> connectedSorted,
        ICollection<ulong> signalingReady,
        List<ulong> remove,
        List<ulong> add)
    {
        remove.Clear();
        add.Clear();

        foreach (ulong clientId in current)
            if (!Contains(connectedSorted, clientId) || !signalingReady.Contains(clientId))
                remove.Add(clientId);

        foreach (ulong clientId in connectedSorted)
            if (signalingReady.Contains(clientId) && !Contains(current, clientId))
                add.Add(clientId);
    }

    /// <summary>참가자 목록에 없는 사람의 준비 표시(메시 준비, 경기 준비)를 골라낸다.</summary>
    public static void RetainOnly(IReadOnlyList<ulong> flags, IReadOnlyList<ulong> participants, List<ulong> remove)
    {
        remove.Clear();
        foreach (ulong clientId in flags)
            if (!Contains(participants, clientId))
                remove.Add(clientId);
    }

    /// <summary>참가자 모두에게 준비 표시가 있는지. 참가자가 없으면 true.</summary>
    public static bool AllFlagged(IReadOnlyList<ulong> participants, IReadOnlyList<ulong> flags)
    {
        foreach (ulong clientId in participants)
            if (!Contains(flags, clientId))
                return false;
        return true;
    }

    /// <summary>
    /// 메시 참가자를 다시 설정해도 되는지. 방을 나가는 동안(방 ID를 비웠거나 네트워크가 꺼지는 중)에는
    /// 참가자 목록이 바뀌어도 메시를 건드리지 않는다.
    /// </summary>
    public static bool CanConfigureMesh(bool hasMesh, string roomId, bool isListening, bool shutdownInProgress)
    {
        return hasMesh && !string.IsNullOrWhiteSpace(roomId) && isListening && !shutdownInProgress;
    }

    private static bool Contains(IReadOnlyList<ulong> ids, ulong clientId)
    {
        for (int i = 0; i < ids.Count; i++)
            if (ids[i] == clientId)
                return true;
        return false;
    }
}
