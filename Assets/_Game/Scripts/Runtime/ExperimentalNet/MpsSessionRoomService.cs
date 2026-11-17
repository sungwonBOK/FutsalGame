using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Multiplayer;
using Unity.Services.Relay.Models;

public sealed class MpsSessionRoomService : IRoomService
{
    public const string BuildPropertyKey = "build";

    private readonly string buildKey;
    public ISession ActiveSession { get; private set; }

    public MpsSessionRoomService(string buildKey)
    {
        if (string.IsNullOrWhiteSpace(buildKey))
            throw new ArgumentException("A build key is required.", nameof(buildKey));

        this.buildKey = buildKey;
    }

    public async Task<MpsRoomDefinition> CreateRoomAsync(string roomName, int maxPlayers, bool isPrivate)
    {
        if (!MpsRoomDefinition.TryCreate(roomName, maxPlayers, isPrivate, buildKey, out MpsRoomDefinition requestedRoom))
            throw new ArgumentException("The room name or player limit is invalid.");

        RequireNoActiveSession();
        await RelayConnectionService.InitializeAsync();

        SessionOptions options = new SessionOptions
        {
            Name = requestedRoom.Name,
            MaxPlayers = requestedRoom.MaxPlayers,
            IsPrivate = requestedRoom.IsPrivate,
            IsLocked = false,
            SessionProperties = new Dictionary<string, SessionProperty>
            {
                {
                    BuildPropertyKey,
                    new SessionProperty(buildKey, VisibilityPropertyOptions.Public, PropertyIndex.String1)
                }
            }
        }.WithRelayNetwork(new RelayNetworkOptions()).WithNetworkOptions(ControlConnectionOptions());

        ActiveSession = await MultiplayerService.Instance.CreateSessionAsync(options);
        return DescribeActiveSession();
    }

    public async Task<MpsRoomDefinition[]> BrowsePublicRoomsAsync()
    {
        await RelayConnectionService.InitializeAsync();

        QuerySessionsResults query = await MultiplayerService.Instance.QuerySessionsAsync(new QuerySessionsOptions
        {
            Count = 25,
            FilterOptions = new List<FilterOption>
            {
                new FilterOption(FilterField.AvailableSlots, "0", FilterOperation.Greater),
                new FilterOption(FilterField.StringIndex1, buildKey, FilterOperation.Equal)
            },
            SortOptions = new List<SortOption>
            {
                new SortOption(SortOrder.Descending, SortField.LastUpdated)
            }
        });

        List<MpsRoomDefinition> rooms = new List<MpsRoomDefinition>(query.Sessions.Count);
        foreach (ISessionInfo session in query.Sessions)
        {
            if (session.IsLocked)
                continue;

            string roomBuildKey = session.Properties.TryGetValue(BuildPropertyKey, out SessionProperty buildProperty)
                ? buildProperty.Value
                : string.Empty;

            rooms.Add(MpsRoomDefinition.ForRemote(
                session.Id,
                session.Name,
                session.MaxPlayers,
                session.MaxPlayers - session.AvailableSlots,
                false,
                roomBuildKey));
        }

        return MpsRoomBrowserPolicy.FilterCompatible(rooms, buildKey);
    }

    public async Task<MpsRoomDefinition> JoinRoomAsync(string roomId)
    {
        if (string.IsNullOrWhiteSpace(roomId))
            throw new ArgumentException("A session id is required.", nameof(roomId));

        RequireNoActiveSession();
        await RelayConnectionService.InitializeAsync();
        ActiveSession = await MultiplayerService.Instance.JoinSessionByIdAsync(roomId, JoinOptions());
        return DescribeCompatibleSession();
    }

    public async Task<MpsRoomDefinition> JoinByCodeAsync(string code)
    {
        string normalizedCode = NormalizeSessionCode(code);
        if (normalizedCode.Length == 0)
            throw new ArgumentException("Enter the room code using letters and numbers.", nameof(code));

        RequireNoActiveSession();
        await RelayConnectionService.InitializeAsync();
        ActiveSession = await MultiplayerService.Instance.JoinSessionByCodeAsync(normalizedCode, JoinOptions());
        return DescribeCompatibleSession();
    }

    public async Task LeaveAsync()
    {
        ISession session = ActiveSession;
        if (session == null)
            return;

        try
        {
            if (session.State != SessionState.Deleted && (session.IsHost || session.IsMember))
            {
                if (session.IsHost)
                    await session.AsHost().DeleteAsync();
                else
                    await session.LeaveAsync();
            }
        }
        catch (SessionException error) when (error.Error == SessionError.SessionNotFound || error.Error == SessionError.SessionDeleted || error.Error == SessionError.NotInLobby)
        {
            // The room can disappear while the host and guest are leaving concurrently.
        }

        ActiveSession = null;
    }

    public async Task SetLockedAsync(bool locked)
    {
        IHostSession host = ActiveSession.AsHost();
        host.IsLocked = locked;
        await host.SavePropertiesAsync();
    }

    public static string NormalizeSessionCode(string code)
    {
        string normalized = (code ?? string.Empty).Trim().ToUpperInvariant();
        foreach (char character in normalized)
            if ((character < 'A' || character > 'Z') && (character < '0' || character > '9'))
                return string.Empty;

        return normalized;
    }

    private void RequireNoActiveSession()
    {
        if (ActiveSession != null)
            throw new InvalidOperationException("Leave the current room before joining another one.");
    }

    private MpsRoomDefinition DescribeCompatibleSession()
    {
        MpsRoomDefinition room = DescribeActiveSession();
        if (room.BuildKey != buildKey)
            throw new InvalidOperationException("This room was created by a different game version.");

        return room;
    }

    private MpsRoomDefinition DescribeActiveSession()
    {
        ISession session = ActiveSession;
        string remoteBuild = session.Properties.TryGetValue(BuildPropertyKey, out SessionProperty buildProperty)
            ? buildProperty.Value
            : string.Empty;
        return MpsRoomDefinition.ForRemote(session.Id, session.Name, session.MaxPlayers, session.PlayerCount, session.IsPrivate, remoteBuild);
    }

    private static JoinSessionOptions JoinOptions() => new JoinSessionOptions().WithNetworkOptions(ControlConnectionOptions());

    // The room and signaling connection stays reachable on networks that block peer UDP.
    private static NetworkOptions ControlConnectionOptions() => new NetworkOptions { RelayProtocol = RelayProtocol.WSS };
}
