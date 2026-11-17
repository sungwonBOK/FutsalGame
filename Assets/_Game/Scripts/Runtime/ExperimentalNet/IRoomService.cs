using System.Threading.Tasks;

/// <summary>
/// Control-plane contract for room discovery and membership. Gameplay
/// code does not depend on the current MPS implementation behind this boundary.
/// </summary>
public interface IRoomService
{
    Task<MpsRoomDefinition> CreateRoomAsync(string roomName, int maxPlayers, bool isPrivate);
    Task<MpsRoomDefinition[]> BrowsePublicRoomsAsync();
    Task<MpsRoomDefinition> JoinRoomAsync(string roomId);
    Task<MpsRoomDefinition> JoinByCodeAsync(string code);
    Task LeaveAsync();
}
