namespace GameHub.Tests.Integration;

using System.Collections.Concurrent;
using System.Text.Json;
using GameHub.Application.Common.Interfaces;
using GameHub.Application.GameEngines;
using GameHub.Application.GameEngines.ConnectFour;
using GameHub.Application.Matches.DTOs;
using GameHub.Application.Matches.Queries;
using GameHub.Application.Matches.Services;
using GameHub.Application.Realtime;
using GameHub.Domain.Constants;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using GameHub.Infrastructure.Extensions;
using GameHub.Infrastructure.RealTime;
using GameHub.Presentation.RealTime;
using GameHub.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

public partial class MatchFlowTests : IAsyncLifetime
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;
    private static readonly JoinMatchRequest JoinPlayer = new(null, null, ParticipantType.Player);
    private readonly ManualClock _clock = new();
    private TestDb _database = null!;
    private ServiceProvider _services = null!;
    private readonly ConcurrentQueue<(string EventName, MatchStatus Status)> _notifications = new();
    private readonly ConcurrentQueue<JsonElement> _startFailures = new();
    private int _gameId;
    private int _ownerId;
    private int _secondId;
    private int _thirdId;
    private bool _failInitialization;

    public async ValueTask InitializeAsync()
    {
        _database = await TestDb.CreateAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => _database.NewContext());
        services.SetupWebSocket().AddGameConnectionHandlers().AddApplicationServices();
        services.AddSingleton<TimeProvider>(_clock);
        services.AddSingleton<IRealtimeNotifier>(new RecordingNotifier(_database, _notifications, _startFailures));
        services.AddKeyedScoped<IInternalGame>(new GameEngineKey("test", 1), (provider, _) => new FakeInternalGame
        {
            InitializeGame = async (match, cancellationToken) =>
            {
                var game = new ConnectFourGame(provider.GetRequiredService<AppDbContext>());
                await game.InitializeAsync(match, cancellationToken);
                if (_failInitialization)
                    throw new InvalidOperationException("Fallo de prueba");
            }
        });
        services.AddKeyedScoped<IInternalGame>(new GameEngineKey("test", 2), (_, _) => new FakeInternalGame
        {
            Seats = [7, 3, 5],
            ValidateConfiguration = match => match.Configurations.Any(setting => setting.Name == "mode" && setting.Value == "true")
        });
        _services = services.BuildServiceProvider();

        await using var context = _database.NewContext();
        var users = new[] { new User { Nickname = "owner" }, new User { Nickname = "second" }, new User { Nickname = "third" } };
        context.HubUsers.AddRange(users);
        var game = new Game { GameModule = GameModuleKeys.ConnectFour, Version = 1, EngineVersion = 1, MinPlayers = 2, MaxPlayers = 2, Hidden = false };
        context.Games.Add(game);
        await context.SaveChangesAsync(Cancellation);
        _gameId = game.Id;
        _ownerId = users[0].Id;
        _secondId = users[1].Id;
        _thirdId = users[2].Id;
    }

    public async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        await _database.DisposeAsync();
    }

    [Fact]
    public async Task Reconnect_AfterLobbyDeadlineBeforeCleanup_KeepsSeatButGameDeadlineIsStrict()
    {
        var room = await CreateRoomAsync();
        var presence = _services.GetRequiredService<MatchPresence>();
        var owner = Assert.Single(room.Participants);
        presence.Connect(room.Id, owner.Id, MatchStatus.Pending, "first");
        Assert.True(presence.Disconnect(room.Id, owner.Id, "first"));
        _clock.Advance(121);
        Assert.Contains(room.Id, presence.GetDueMatchIds());

        Assert.Equal(ConnectionChange.Reconnected,
            presence.Connect(room.Id, owner.Id, MatchStatus.Pending, "second"));
        Assert.Empty(presence.GetDueMatchIds());
        await using var scope = _services.CreateAsyncScope();
        var lifecycle = scope.ServiceProvider.GetRequiredService<MatchLifecycleService>();
        await lifecycle.ExpireDisconnectedAsync(room.Id, Cancellation);

        var started = (await JoinRoomAsync(room.Id, _secondId)).Response!;
        Assert.Equal(MatchStatus.Started, started.Status);
        Assert.Equal(owner.Id, started.OwnerId);
        _clock.Advance(60);
        Assert.Equal(ConnectionChange.Expired,
            presence.Connect(room.Id, owner.Id, MatchStatus.Started, "board"));
    }

    [Fact]
    public async Task Join_WhenPendingDeadlinePassedBeforeCleanup_StartsWithFreshGameDeadline()
    {
        var room = await CreateRoomAsync();
        _clock.Advance(121);
        var presence = _services.GetRequiredService<MatchPresence>();
        Assert.Contains(room.Id, presence.GetDueMatchIds());

        var started = (await JoinRoomAsync(room.Id, _secondId)).Response!;
        Assert.Equal(MatchStatus.Started, started.Status);
        Assert.Empty(presence.GetDueMatchIds());
        _clock.Advance(59);
        Assert.Equal(ConnectionChange.Unchanged,
            presence.Connect(room.Id, Assert.Single(room.Participants).Id, MatchStatus.Started, "board"));
    }

    private async Task SetGameAsync(int minimum, int? maximum, string module = "test")
    {
        await using var context = _database.NewContext();
        var game = await context.Games.SingleAsync(Cancellation);
        game.MinPlayers = minimum;
        game.MaxPlayers = maximum;
        game.GameModule = module;
        await context.SaveChangesAsync(Cancellation);
    }

    private async Task<MatchResponse> CreateRoomAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<MatchService>();
        var request = new CreateCustomMatchRequest(_gameId, MatchVisibility.Private, "password", 2, null);
        var result = await service.CreateCustomMatchAsync(request, _ownerId, Cancellation);
        return Assert.IsType<MatchResponse>(result.Response);
    }

    private async Task<MatchOperationResult> JoinRoomAsync(int matchId, int userId, int? seat = null)
    {
        await using var scope = _services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<MatchParticipationService>();
        return await service.JoinByIdAsync(matchId, JoinPlayer with { Password = "password", Seat = seat }, userId, Cancellation);
    }

    private async Task<MatchOperationResult> StartRoomAsync(int matchId)
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<MatchLifecycleService>()
            .StartMatchAsync(matchId, _ownerId, Cancellation);
    }

    private async Task<MatchOperationResult> LeaveRoomAsync(int matchId, int userId)
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<MatchParticipationService>()
            .LeaveMatchAsync(matchId, userId, Cancellation);
    }

    [Fact]
    public async Task Match_WhenCatalogChanges_UsesOriginalEngineForJoinMoveSnapshotAndAbandonment()
    {
        var room = await CreateRoomAsync();
        await using (var catalog = _database.NewContext())
        {
            var game = await catalog.Games.SingleAsync(Cancellation);
            game.GameModule = "test";
            game.Version = 4;
            game.EngineVersion = 2;
            game.MinPlayers = 3;
            game.MaxPlayers = 5;
            game.MaxDuration = TimeSpan.FromMinutes(20);
            game.HostingMode = GameHostingMode.ExternalService;
            game.Hidden = true;
            await catalog.SaveChangesAsync(Cancellation);
        }

        var started = (await JoinRoomAsync(room.Id, _secondId)).Response!;
        Assert.Equal(MatchStatus.Started, started.Status);
        Assert.Equal(GameModuleKeys.ConnectFour, started.GameModule);
        Assert.Equal(1, started.GameVersion);
        Assert.Equal(1, started.EngineVersion);
        Assert.Equal(2, started.MinPlayers);
        Assert.Equal(2, started.MaxPlayers);
        Assert.Null(started.MaxDuration);

        await PlayMoveAsync(room.Id, _secondId, 0);
        await using var scope = _services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var match = await context.Matches.WithDetails().SingleAsync(Cancellation);
        var broadcaster = Assert.IsType<MatchBroadcaster>(scope.ServiceProvider.GetRequiredService<IMatchBroadcaster>());
        var state = await broadcaster.BuildMatchStateAsync(match, Cancellation);
        Assert.Equal(2, state!.Revision);
        Assert.Equal([2], state.ActiveSeats);

        var final = (await LeaveRoomAsync(room.Id, _ownerId)).Response!;
        Assert.Equal(MatchEndReason.Abandoned, final.EndReason);
        Assert.Equal([1], final.WinnerSeats);
    }

    [Fact]
    public async Task CreateMatch_WhenOnlyAnotherEngineVersionIsRegistered_RejectsNewRoomsButKeepsOldOnesPlayable()
    {
        var room = await CreateRoomAsync();
        await using var context = _database.NewContext();
        var game = await context.Games.SingleAsync(Cancellation);
        game.EngineVersion = 2;
        await context.SaveChangesAsync(Cancellation);

        await using var scope = _services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<MatchService>();
        var request = new CreateCustomMatchRequest(_gameId, MatchVisibility.Public, null, null, null);
        var result = await service.CreateCustomMatchAsync(request, _ownerId, Cancellation);
        Assert.Equal(MatchError.GameUnavailable, result.Error);
        Assert.Equal(1, await context.Matches.CountAsync(Cancellation));
        Assert.Equal(MatchStatus.Started, (await JoinRoomAsync(room.Id, _secondId)).Response!.Status);
    }

    [Fact]
    public async Task MissingEngineVersion_RefusesAdmissionStartAndAbandonmentWithoutMutatingRooms()
    {
        await SetGameAsync(2, 3);
        var pending = await CreateRoomAsync();
        await JoinRoomAsync(pending.Id, _secondId);
        var started = await CreateRoomAsync();
        await JoinRoomAsync(started.Id, _secondId);
        await StartRoomAsync(started.Id);
        var events = _notifications.Count;

        // Simular otra instalación que conserva el módulo, pero solo ofrece la versión 2.
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => _database.NewContext());
        services.SetupWebSocket().AddGameConnectionHandlers().AddApplicationServices();
        services.AddSingleton<TimeProvider>(_clock);
        services.AddSingleton<IRealtimeNotifier>(new RecordingNotifier(_database, _notifications, _startFailures));
        services.AddKeyedScoped<IInternalGame>(new GameEngineKey("test", 2), (_, _) => new FakeInternalGame());
        await using var deployment = services.BuildServiceProvider();
        await using var scope = deployment.CreateAsyncScope();
        var admissions = scope.ServiceProvider.GetRequiredService<MatchParticipationService>();
        var lifecycle = scope.ServiceProvider.GetRequiredService<MatchLifecycleService>();
        var join = await admissions.JoinByCodeAsync(pending.JoinCode!, JoinPlayer, _thirdId, Cancellation);
        var start = await lifecycle.StartMatchAsync(pending.Id, _ownerId, Cancellation);
        var leave = await admissions.LeaveMatchAsync(started.Id, _ownerId, Cancellation);
        Assert.Equal(MatchError.GameUnavailable, join.Error);
        Assert.Equal(MatchError.GameUnavailable, start.Error);
        Assert.Equal(MatchError.GameUnavailable, leave.Error);

        await using var verification = _database.NewContext();
        var rooms = await verification.Matches.WithParticipants().ToDictionaryAsync(match => match.Id, Cancellation);
        Assert.True(rooms[pending.Id].IsPending);
        Assert.Equal(2, rooms[pending.Id].Participants.Count);
        Assert.Equal(pending.JoinCode, rooms[pending.Id].JoinCode);
        Assert.True(rooms[started.Id].IsStarted);
        Assert.Equal(1, rooms[started.Id].Revision);
        Assert.All(rooms[started.Id].Participants, player => Assert.Null(player.AbandonedAt));
        Assert.Equal(events, _notifications.Count);
    }

    [Fact]
    public async Task CreateCustomMatch_PersistsReadOnlyCollectionsWithCurrentSchema()
    {
        await using var setup = _database.NewContext();
        Assert.False(setup.Database.HasPendingModelChanges());
        var setting = new GameConfiguration
        {
            GameId = _gameId,
            Configuration = new Configuration
            {
                Name = "test-option",
                Scope = ConfigurationScope.Match,
                DataType = ConfigurationDataType.Boolean,
                Validation = new ConfigurationValidation()
            }
        };
        setup.GameConfigurations.Add(setting);
        await setup.SaveChangesAsync(Cancellation);

        await using var scope = _services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<MatchService>();
        var request = new CreateCustomMatchRequest(_gameId, MatchVisibility.Public, null, 1,
            [new MatchConfigurationRequest(setting.Id, "true")]);
        var result = await service.CreateCustomMatchAsync(request, _ownerId, Cancellation);
        Assert.Equal("true", Assert.Single(result.Response!.Configurations).Value);

        await using var verification = _database.NewContext();
        var restored = await verification.Matches.WithDetails().WithGame().SingleAsync(Cancellation);
        Assert.True(restored.IsOwner(_ownerId));
        Assert.Same(restored.Owner, Assert.Single(restored.Participants));
        var configuration = Assert.Single(restored.Configurations);
        Assert.Equal(setting.Id, configuration.GameConfigurationId);
        Assert.Equal("true", configuration.Value);
        var collection = Assert.IsAssignableFrom<ICollection<MatchConfiguration>>(restored.Configurations);
        Assert.Throws<NotSupportedException>(collection.Clear);
    }

    [Fact]
    public async Task CreateCustomMatch_WhenConnectFourHasThreeSeats_RejectsInvalidSettings()
    {
        await SetGameAsync(2, 3, GameModuleKeys.ConnectFour);
        await using var scope = _services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<MatchService>();
        var request = new CreateCustomMatchRequest(_gameId, MatchVisibility.Public, null, 1, null);
        var result = await service.CreateCustomMatchAsync(request, _ownerId, Cancellation);
        Assert.Equal(MatchError.InvalidSettings, result.Error);
    }

    [Fact]
    public async Task JoinByCode_WhenFull_StartsOnceAndInvalidatesInvitation()
    {
        await using var scope = _services.CreateAsyncScope();
        using var hub = ActivatorUtilities.CreateInstance<MatchHub>(scope.ServiceProvider);
        var matches = scope.ServiceProvider.GetRequiredService<MatchService>();
        var admissions = scope.ServiceProvider.GetRequiredService<MatchParticipationService>();
        var room = await CreateRoomAsync();
        Assert.NotNull(room.JoinCode);
        var outsider = await matches.GetMatchAsync(room.Id, _thirdId, Cancellation);
        Assert.Null(outsider.Response!.JoinCode);
        Assert.Null(outsider.Response.Revision);
        await using var context = _database.NewContext();
        Assert.False(await context.Matches.ApplySearch(room.JoinCode).AnyAsync(Cancellation));

        var preview = (await matches.PreviewInvitationAsync(room.JoinCode, _secondId, Cancellation)).Response!;
        Assert.Equal(room.Id, preview.Id);
        Assert.Equal(MatchStatus.Pending, preview.Status);
        Assert.Single(preview.Participants);
        Assert.Null(preview.JoinCode);
        Assert.Null(preview.Revision);
        Assert.Single((await matches.GetMatchAsync(room.Id, _ownerId, Cancellation)).Response!.Participants);

        var started = await admissions.JoinByCodeAsync(room.JoinCode, JoinPlayer, _secondId, Cancellation);
        Assert.Equal(MatchError.MatchNotFound, (await matches.PreviewInvitationAsync(room.JoinCode, _secondId, Cancellation)).Error);
        Assert.Equal(MatchStatus.Started, started.Response!.Status);
        Assert.Equal(1, started.Response.Revision);
        Assert.Equal(1, started.Response.Participants.Single(player => player.UserId == _secondId).Seat);
        Assert.Null(started.Response.JoinCode);
        var board = await context.ConnectFourInstances.SingleAsync(Cancellation);
        Assert.Equal(1, (int)board.Turn);
        Assert.All(board.BoardState.SelectMany(row => row), cell => Assert.Equal(0, cell));
        Assert.Equal(MatchError.MatchNotFound, (await admissions.JoinByCodeAsync(room.JoinCode, JoinPlayer, _secondId, Cancellation)).Error);
        Assert.Equal(1, (await JoinRoomAsync(room.Id, _secondId, 2)).Response!.Revision);
        Assert.Equal(1, (await StartRoomAsync(room.Id)).Response!.Revision);
        Assert.Single(_notifications, notice => notice == ("MatchStarted", MatchStatus.Started));
    }

    [Fact]
    public async Task JoinById_EnforcesAccessAndSeatRules()
    {
        var room = await CreateRoomAsync();
        await using var scope = _services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<MatchParticipationService>();
        Assert.Equal(MatchError.MatchNotFound, (await JoinRoomAsync(-1, _secondId)).Error);
        var spectator = JoinPlayer with { Type = ParticipantType.Spectator };
        Assert.Equal(MatchError.InvalidSettings, (await service.JoinByIdAsync(room.Id, spectator, _secondId, Cancellation)).Error);
        Assert.Equal(MatchError.InvalidPassword, (await service.JoinByIdAsync(room.Id, JoinPlayer, _secondId, Cancellation)).Error);
        Assert.Equal(MatchError.SeatUnavailable, (await JoinRoomAsync(room.Id, _secondId, 2)).Error);
        Assert.Equal(MatchError.SeatUnavailable, (await JoinRoomAsync(room.Id, _secondId, 3)).Error);
        Assert.Equal(MatchStatus.Started, (await JoinRoomAsync(room.Id, _secondId)).Response!.Status);
        Assert.NotEqual(room.Id, (await CreateRoomAsync()).Id);
        await SetGameAsync(2, 2, "missing");
        var request = new CreateCustomMatchRequest(_gameId, MatchVisibility.Public, null, null, null);
        await using var creationScope = _services.CreateAsyncScope();
        var result = await creationScope.ServiceProvider.GetRequiredService<MatchService>().CreateCustomMatchAsync(request, _ownerId, Cancellation);
        Assert.Equal(MatchError.GameUnavailable, result.Error);
    }

    [Fact]
    public async Task InitializeGame_WhenEngineThrows_PreservesAdmissionAndAllowsOwnerRetry()
    {
        await SetGameAsync(2, 2);
        _failInitialization = true;
        var room = await CreateRoomAsync();
        var admission = await JoinRoomAsync(room.Id, _secondId);
        Assert.Equal(MatchStatus.Pending, admission.Response!.Status);
        var jsonOptions = JsonSerializerOptions.Web;
        var failedResponse = JsonSerializer.SerializeToElement(admission.Response, jsonOptions);
        Assert.Equal("core.initialization_failed", failedResponse.GetProperty("startErrorCode").GetString());
        var failureEvent = Assert.Single(_startFailures);
        Assert.Equal(room.Id, failureEvent.GetProperty("matchId").GetInt32());
        Assert.Equal("core.initialization_failed", failureEvent.GetProperty("code").GetString());
        Assert.Contains(("MatchStartFailed", MatchStatus.Pending), _notifications);
        Assert.Null(admission.Response.JoinCode);
        await using var context = _database.NewContext();
        Assert.Equal(2, await context.Participants.CountAsync(Cancellation));
        Assert.False(await context.ConnectFourInstances.AnyAsync(Cancellation));
        Assert.DoesNotContain(_notifications, notice => notice.EventName == "MatchStarted");

        await using var scope = _services.CreateAsyncScope();
        var matches = scope.ServiceProvider.GetRequiredService<MatchService>();
        var details = await matches.GetMatchAsync(room.Id, _ownerId, Cancellation);
        var detailsJson = JsonSerializer.SerializeToElement(details.Response, jsonOptions);
        Assert.False(detailsJson.TryGetProperty("startErrorCode", out _));
        var reentry = await JoinRoomAsync(room.Id, _secondId);
        Assert.Equal(MatchStatus.Pending, reentry.Response!.Status);
        Assert.Null(reentry.Response.StartErrorCode);
        Assert.Single(_startFailures);

        var failedRetry = await StartRoomAsync(room.Id);
        Assert.Equal("core.initialization_failed", failedRetry.Response!.StartErrorCode);
        Assert.Equal(2, _startFailures.Count);
        _failInitialization = false;
        var lifecycle = scope.ServiceProvider.GetRequiredService<MatchLifecycleService>();
        Assert.Equal(MatchError.AccessDenied, (await lifecycle.StartMatchAsync(room.Id, _secondId, Cancellation)).Error);
        var retries = await Task.WhenAll(StartRoomAsync(room.Id), StartRoomAsync(room.Id));
        Assert.All(retries, result => Assert.Equal(MatchStatus.Started, result.Response!.Status));
        Assert.All(retries, result => Assert.Null(result.Response!.StartErrorCode));
        Assert.Equal(2, _startFailures.Count);
        Assert.Equal(1, await context.ConnectFourInstances.CountAsync(Cancellation));
        Assert.Single(_notifications, notice => notice.EventName == "MatchStarted");
    }

    [Fact]
    public async Task LeavePending_TransfersByAdmissionOrderAndRotatesCode()
    {
        await SetGameAsync(2, null);
        var room = await CreateRoomAsync();
        await JoinRoomAsync(room.Id, _secondId, 3);
        await JoinRoomAsync(room.Id, _thirdId, 1);
        var departure = await LeaveRoomAsync(room.Id, _ownerId);
        Assert.Null(departure.Response!.JoinCode);
        await using var scope = _services.CreateAsyncScope();
        var matches = scope.ServiceProvider.GetRequiredService<MatchService>();
        var current = (await matches.GetMatchAsync(room.Id, _secondId, Cancellation)).Response!;
        Assert.Equal(MatchStatus.Pending, current.Status);
        Assert.Equal(_ownerId, current.CreatorUserId);
        Assert.True(current.IsCustomMatch);
        Assert.Equal(current.Participants.Single(player => player.UserId == _secondId).Id, current.OwnerId);
        Assert.NotNull(current.JoinCode);
        Assert.NotEqual(room.JoinCode, current.JoinCode);
        var admissions = scope.ServiceProvider.GetRequiredService<MatchParticipationService>();
        var expired = await admissions.JoinByCodeAsync(room.JoinCode!, JoinPlayer, _ownerId, Cancellation);
        Assert.Equal(MatchError.MatchNotFound, expired.Error);
        await LeaveRoomAsync(room.Id, _secondId);
        var canceled = await LeaveRoomAsync(room.Id, _thirdId);
        Assert.Equal(MatchStatus.Canceled, canceled.Response!.Status);
        Assert.Null(canceled.Response.OwnerId);
        Assert.Contains(("MatchCanceled", MatchStatus.Canceled), _notifications);
    }

    [Fact]
    public async Task StartMatch_WhenThirdPlayerJoins_InitializesExactlyOnce()
    {
        await SetGameAsync(2, 3);
        var room = await CreateRoomAsync();
        Assert.Equal(MatchError.NotEnoughPlayers, (await StartRoomAsync(room.Id)).Error);
        await JoinRoomAsync(room.Id, _secondId);
        var outcomes = await Task.WhenAll(StartRoomAsync(room.Id), JoinRoomAsync(room.Id, _thirdId));
        await using var context = _database.NewContext();
        var match = await context.Matches.Include(item => item.Participants).SingleAsync(Cancellation);
        Assert.Equal(1, match.Revision);
        Assert.Equal(outcomes[1].Error is null ? 3 : 2, match.Participants.Count);
        Assert.Equal(1, await context.ConnectFourInstances.CountAsync(Cancellation));
        Assert.Single(_notifications, notice => notice.EventName == "MatchStarted");
    }

    [Fact]
    public async Task JoinMatch_WhenTwoPlayersChooseSameSeat_AdmitsOnlyOne()
    {
        await SetGameAsync(2, 3);
        var room = await CreateRoomAsync();
        var outcomes = await Task.WhenAll(JoinRoomAsync(room.Id, _secondId, 1), JoinRoomAsync(room.Id, _thirdId, 1));
        Assert.Single(outcomes, result => result.Error == MatchError.SeatUnavailable);
        Assert.Single(outcomes, result => result.Response?.Participants.Count == 2);
    }

    [Fact]
    public async Task LeaveMatch_WhenEngineAllowsContinuation_RecordsEachDepartureOnce()
    {
        await SetGameAsync(2, 3);
        var room = await CreateRoomAsync();
        await JoinRoomAsync(room.Id, _secondId);
        await JoinRoomAsync(room.Id, _thirdId);

        var firstExit = (await LeaveRoomAsync(room.Id, _secondId)).Response!;
        Assert.Equal(MatchStatus.Started, firstExit.Status);
        Assert.Null(firstExit.Revision);
        Assert.Null(firstExit.EndedAt);
        Assert.Null(firstExit.EndReason);
        Assert.Empty(firstExit.WinnerSeats);
        var firstTimestamp = firstExit.Participants.Single(player => player.UserId == _secondId).AbandonedAt;
        Assert.NotNull(firstTimestamp);

        await using var scope = _services.CreateAsyncScope();
        var broadcaster = Assert.IsType<MatchBroadcaster>(scope.ServiceProvider.GetRequiredService<IMatchBroadcaster>());
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var match = await context.Matches.Include(item => item.Game).Include(item => item.Participants).SingleAsync(Cancellation);
        var snapshot = await broadcaster.BuildMatchStateAsync(match, Cancellation);
        Assert.Equal([2], snapshot!.ActiveSeats);
        Assert.Null(snapshot.Result);

        var notificationCount = _notifications.Count;
        var repeatedExit = (await LeaveRoomAsync(room.Id, _secondId)).Response!;
        Assert.Null(repeatedExit.Revision);
        Assert.Equal(notificationCount, _notifications.Count);
        var departureTime = repeatedExit.Participants.Single(player => player.UserId == _secondId).AbandonedAt;
        Assert.NotNull(departureTime);
        Assert.Equal(firstTimestamp.Value, departureTime.Value, TimeSpan.FromMicroseconds(1));
        var reentry = (await JoinRoomAsync(room.Id, _secondId)).Response!;
        Assert.Equal(departureTime, reentry.Participants.Single(player => player.UserId == _secondId).AbandonedAt);

        await PlayMoveAsync(room.Id, _secondId, 0);
        await PlayMoveAsync(room.Id, _thirdId, 1);
        var secondExit = (await LeaveRoomAsync(room.Id, _thirdId)).Response!;
        Assert.Equal(MatchStatus.Finished, secondExit.Status);
        Assert.Equal(4, secondExit.Revision);
        Assert.Equal([2], secondExit.WinnerSeats);

        await using var verification = _database.NewContext();
        var players = await verification.Participants.OrderBy(player => player.Seat).ToListAsync(Cancellation);
        Assert.Equal(3, players.Count);
        Assert.Equal(departureTime, players[0].AbandonedAt);
        Assert.Null(players[1].AbandonedAt);
        Assert.NotNull(players[2].AbandonedAt);
    }

    [Fact]
    public async Task StartMatch_WhenPlayerLeaves_UsesConfirmedState()
    {
        await SetGameAsync(2, 3);
        var room = await CreateRoomAsync();
        await JoinRoomAsync(room.Id, _secondId);
        var outcomes = await Task.WhenAll(StartRoomAsync(room.Id), LeaveRoomAsync(room.Id, _secondId));
        await using var context = _database.NewContext();
        var match = await context.Matches.Include(item => item.Participants).SingleAsync(Cancellation);
        if (outcomes[0].Error == MatchError.NotEnoughPlayers)
        {
            Assert.Equal(MatchStatus.Pending, match.Status);
            Assert.Single(match.Participants);
            return;
        }
        Assert.Equal(MatchStatus.Finished, match.Status);
        Assert.Equal(_secondId, Assert.Single(match.Participants, player => player.AbandonedAt.HasValue).UserId);
        Assert.Equal([2], match.WinnerSeats);
        Assert.Equal(2, match.Participants.Count);
    }

    [Fact]
    public async Task CancelMatch_WhenPlayerJoins_OnlyAdminCanCancelAfterStart()
    {
        var room = await CreateRoomAsync();
        await using var scope = _services.CreateAsyncScope();
        var lifecycle = scope.ServiceProvider.GetRequiredService<MatchLifecycleService>();
        var results = await Task.WhenAll(JoinRoomAsync(room.Id, _secondId),
            lifecycle.CancelMatchAsync(room.Id, _ownerId, false, Cancellation));
        Assert.Single(results, result => result.Error is null);
        if (results[0].Response is not null)
        {
            Assert.Equal(MatchError.AccessDenied, results[1].Error);
            await using var adminScope = _services.CreateAsyncScope();
            var admin = adminScope.ServiceProvider.GetRequiredService<MatchLifecycleService>();
            Assert.Equal(MatchStatus.Canceled, (await admin.CancelMatchAsync(room.Id, _thirdId, true, Cancellation)).Response!.Status);
        }
        await using var context = _database.NewContext();
        var match = await context.Matches.SingleAsync(Cancellation);
        Assert.Equal(MatchStatus.Canceled, match.Status);
        Assert.Empty(match.WinnerSeats);
        Assert.Null(match.EndReason);
        Assert.Single(_notifications, notice => notice.EventName == "MatchCanceled");
    }

    [Fact]
    public async Task CreateMatch_WhenAlreadyFull_StartsImmediately()
    {
        await SetGameAsync(1, 1);
        await using var scope = _services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<MatchService>();
        var request = new CreateCustomMatchRequest(_gameId, MatchVisibility.Public, null, null, null);
        var result = await service.CreateCustomMatchAsync(request, _ownerId, Cancellation);
        Assert.Equal(MatchStatus.Started, result.Response!.Status);
        Assert.Equal(1, result.Response.Revision);
    }

    [Fact]
    public async Task Move_WhenAnotherClientForfeits_DoesNotOverwriteFinalState()
    {
        var room = await CreateRoomAsync();
        await JoinRoomAsync(room.Id, _secondId);
        await using var scope = _services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var before = await context.Matches.Include(item => item.Game).Include(item => item.Participants).SingleAsync(Cancellation);
        var pipeline = scope.ServiceProvider.GetRequiredService<GameActionPipeline>();
        await LeaveRoomAsync(room.Id, _ownerId);
        await pipeline.ExecuteAsync(before, _secondId, "connection", before.Revision, "PlacePiece", JsonSerializer.SerializeToElement(new { column = 2 }), Cancellation);
        await using var verification = _database.NewContext();
        var final = await verification.Matches.Include(item => item.Participants).SingleAsync(Cancellation);
        Assert.Equal(MatchEndReason.Abandoned, final.EndReason);
        Assert.Equal(2, final.Revision);
        Assert.Equal([1], final.WinnerSeats);
        Assert.Equal(_ownerId, Assert.Single(final.Participants, player => player.AbandonedAt.HasValue).UserId);
        var board = await verification.ConnectFourInstances.SingleAsync(Cancellation);
        Assert.All(board.BoardState.SelectMany(row => row), cell => Assert.Equal(0, cell));
    }

    private async Task PlayMoveAsync(int matchId, int userId, int column)
    {
        await using var scope = _services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var match = await context.Matches.Include(item => item.Game).Include(item => item.Participants)
            .SingleAsync(item => item.Id == matchId, Cancellation);
        var pipeline = scope.ServiceProvider.GetRequiredService<GameActionPipeline>();
        await pipeline.ExecuteAsync(match, userId, "connection", match.Revision, "PlacePiece", JsonSerializer.SerializeToElement(new { column }), Cancellation);
    }

    [Fact]
    public async Task PlayMove_WhenClientsCompete_AppliesOneMoveAndPreservesWinner()
    {
        var room = await CreateRoomAsync();
        await JoinRoomAsync(room.Id, _secondId);
        await Task.WhenAll(PlayMoveAsync(room.Id, _secondId, 0), PlayMoveAsync(room.Id, _secondId, 0));
        await using var verification = _database.NewContext();
        var afterFirstMove = await verification.Matches.AsNoTracking().SingleAsync(Cancellation);
        Assert.Equal(2, afterFirstMove.Revision);

        for (var round = 0; round < 3; round++)
        {
            await PlayMoveAsync(room.Id, _ownerId, 1);
            await PlayMoveAsync(room.Id, _secondId, 0);
        }

        var final = await verification.Matches.SingleAsync(Cancellation);
        Assert.Equal(MatchEndReason.Win, final.EndReason);
        Assert.Equal([1], final.WinnerSeats);
        Assert.Equal(8, final.Revision);
        var departure = await LeaveRoomAsync(room.Id, _ownerId);
        Assert.Equal(MatchEndReason.Win, departure.Response!.EndReason);
        await using var scope = _services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<MatchService>();
        var publicDetails = (await service.GetMatchAsync(room.Id, _thirdId, Cancellation)).Response!;
        Assert.Equal([1], publicDetails.WinnerSeats);
        Assert.Null(publicDetails.Revision);
    }

    private sealed class RecordingNotifier(
        TestDb database, ConcurrentQueue<(string, MatchStatus)> events, ConcurrentQueue<JsonElement> startFailures) : IRealtimeNotifier
    {
        public Task SendToUserAsync(int userId, string eventName, object payload, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public async Task SendToMatchAsync(int matchId, string eventName, object payload, CancellationToken cancellationToken)
        {
            await using var context = database.NewContext();
            var match = await context.Matches.SingleAsync(item => item.Id == matchId, cancellationToken);
            events.Enqueue((eventName, match.Status));
            if (eventName == "MatchStartFailed")
                startFailures.Enqueue(JsonSerializer.SerializeToElement(payload, JsonSerializerOptions.Web));
        }
    }
}
