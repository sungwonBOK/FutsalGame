using Unity.Collections;
using Unity.Netcode;

/// <summary>방에 들어온 사람의 이름과 첫 팀 배치. 이름을 알려 온 시점을 입장 완료로 본다.</summary>
public partial class LobbyController
{
    /// <summary>동기화된 이름. 아직 받지 못했으면 빈 문자열이다.</summary>
    public string GetPlayerName(ulong clientId)
    {
        int index = FindPlayerName(clientId);
        return index >= 0 ? playerNames[index].name.ToString() : string.Empty;
    }

    private void SubmitLocalNickname()
    {
        string nickname = PlayerNickname.Load();
        if (IsServer)
            RegisterPlayer(NetworkManager.LocalClientId, nickname);
        else
            SubmitNicknameRpc(new FixedString64Bytes(nickname));
    }

    [Rpc(SendTo.Server)]
    private void SubmitNicknameRpc(FixedString64Bytes nickname, RpcParams rpcParams = default)
    {
        RegisterPlayer(rpcParams.Receive.SenderClientId, nickname.ToString());
    }

    private void RegisterPlayer(ulong clientId, string nickname)
    {
        if (!IsServer)
            return;

        string cleaned = PlayerNickname.Clean(nickname);
        if (cleaned.Length > 0)
        {
            var entry = new PlayerNameEntry { clientId = clientId, name = new FixedString64Bytes(cleaned) };
            int index = FindPlayerName(clientId);
            if (index >= 0)
                playerNames[index] = entry;
            else
                playerNames.Add(entry);
        }

        if (!matchStarted.Value && !HasTeam(clientId))
        {
            int slot = LobbyTeamJoinPolicy.FindBalancedSlot(SnapshotSlots());
            if (slot >= 0)
                SvSet(slot, Occupant.Human, clientId);
        }
    }

    private void RemovePlayerName(ulong clientId)
    {
        int index = FindPlayerName(clientId);
        if (index >= 0)
            playerNames.RemoveAt(index);
    }

    private int FindPlayerName(ulong clientId)
    {
        for (int i = 0; i < playerNames.Count; i++)
            if (playerNames[i].clientId == clientId)
                return i;
        return -1;
    }

    private bool HasTeam(ulong clientId)
    {
        for (int i = 0; i < slots.Count; i++)
            if (slots[i].type == Occupant.Human && slots[i].clientId == clientId)
                return true;
        return false;
    }
}
