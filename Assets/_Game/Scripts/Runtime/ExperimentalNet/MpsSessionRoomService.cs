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

    /// <summary>다음에 만들거나 들어갈 방에서 Relay에 WebSocket으로 연결할지. 이 플레이어에게만 적용된다.</summary>
    public bool UseWebSocketRelay { get; set; }

    public MpsSessionRoomService(string buildKey)
    {
        if (string.IsNullOrWhiteSpace(buildKey))
            throw new ArgumentException("A build key is required.", nameof(buildKey));

        this.buildKey = buildKey;
    }

    public async Task<MpsRoomDefinition> CreateRoomAsync(string roomName, int maxPlayers, bool isPrivate)
    {
        if (!MpsRoomDefinition.TryCreate(roomName, maxPlayers, isPrivate, buildKey, out MpsRoomDefinition requestedRoom))
            throw new ArgumentException("방 이름이나 인원 설정이 올바르지 않습니다.");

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
            throw new ArgumentException("방 코드는 영문과 숫자로 입력해 주세요.", nameof(code));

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
            throw new InvalidOperationException("지금 있는 방에서 먼저 나가 주세요.");
    }

    private MpsRoomDefinition DescribeCompatibleSession()
    {
        MpsRoomDefinition room = DescribeActiveSession();
        if (room.BuildKey != buildKey)
            throw new InvalidOperationException("다른 게임 버전에서 만든 방입니다.");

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

    private JoinSessionOptions JoinOptions() => new JoinSessionOptions().WithNetworkOptions(ControlConnectionOptions());

    private NetworkOptions ControlConnectionOptions() => new NetworkOptions
    {
        RelayProtocol = UseWebSocketRelay ? RelayProtocol.WSS : RelayProtocol.DTLS
    };
}
