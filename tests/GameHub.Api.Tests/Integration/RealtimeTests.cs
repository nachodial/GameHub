namespace GameHub.Tests.Integration;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Channels;
using GameHub.Application.Auth.Services;
using GameHub.Application.GameEngines;
using GameHub.Application.Matches.DTOs;
using GameHub.Application.Realtime;
using GameHub.Application.Realtime.Contracts;
using GameHub.Domain.Constants;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.RealTime;
using GameHub.Tests.Infrastructure;
using GameHub.Tests.Infrastructure.ConnectFourV2;
using GameHub.Infrastructure.Data;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

public partial class RealtimeTests : IAsyncLifetime
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;
    private readonly string _key = Guid.NewGuid().ToString("N");
    private readonly ManualClock _clock = new();
    private readonly List<HubConnection> _connections = [];
    private TestDb _database = null!;
    private Server _server = null!;
    private HttpClient _owner = null!;
    private HttpClient _guest = null!;
    private int _gameId;

    private sealed class Server(TestDb database, ManualClock clock, string key, bool enableMoveHistory = false) : WebApplicationFactory<Program>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.UseEnvironment("Testing")
                .ConfigureHostConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Postgres"] = database.ConnectionString,
                    ["ConnectionStrings:Redis"] = "localhost",
                    ["Disconnect:CheckInterval"] = "00:00:01",
                    ["Jwt:Key"] = key
                }))
                .ConfigureServices((context, services) =>
                {
                    Assert.Equal(database.ConnectionString, context.Configuration.GetConnectionString("Postgres"));
                    services.AddSingleton<TimeProvider>(clock);
                    if (enableMoveHistory)
                    {
                        services.AddScoped<AppDbContext, MoveHistoryContext>();
                        foreach (var version in new[] { 2, 3 })
                            services.AddKeyedScoped<IInternalGame, MoveHistoryGame>(
                                new GameEngineKey(GameModuleKeys.ConnectFour, version));
                    }
                    services.AddKeyedScoped<IInternalGame>(new GameEngineKey("test", 1), (_, _) => new FakeInternalGame());
                });
            return base.CreateHost(builder);
        }
    }

    public async ValueTask InitializeAsync()
    {
        _database = await TestDb.CreateAsync();
        await using var context = _database.NewContext();
        var game = new Game
        {
            GameModule = GameModuleKeys.ConnectFour, Version = 1, EngineVersion = 1,
            MinPlayers = 2, MaxPlayers = 2, Hidden = false
        };
        context.Games.Add(game);
        await context.SaveChangesAsync(Cancellation);
        _gameId = game.Id;

        _server = new Server(_database, _clock, _key);
        _server.UseKestrel(0);
        _owner = await GuestAsync();
        _guest = await GuestAsync();
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var connection in _connections)
            await connection.DisposeAsync();
        if (_server is not null)
            await _server.DisposeAsync();
        if (_database is not null)
            await _database.DisposeAsync();
    }

    private async Task<HttpClient> GuestAsync()
    {
        var client = _server.CreateClient();
        using var response = await client.PostAsync("/api/auth/anonymous", null, Cancellation);
        var body = await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.GetProperty("token").GetString());
        return client;
    }

    private HubConnection Connect(HttpClient client, int? matchId = null)
    {
        var path = matchId.HasValue ? $"/hubs/game?matchId={matchId}" : "/hubs/realtime";
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(client.BaseAddress!, path), options =>
            {
                options.Transports = HttpTransportType.WebSockets;
                options.AccessTokenProvider = () => Task.FromResult(client.DefaultRequestHeaders.Authorization?.Parameter);
            }).Build();
        _connections.Add(connection);
        return connection;
    }

    private static ChannelReader<JsonElement> Listen(HubConnection connection, string name)
    {
        var messages = Channel.CreateUnbounded<JsonElement>();
        connection.On<JsonElement>(name, value => { messages.Writer.TryWrite(value); });
        return messages.Reader;
    }

    private static Task<JsonElement> NextAsync(ChannelReader<JsonElement> messages)
        => messages.ReadAsync(Cancellation).AsTask().WaitAsync(TimeSpan.FromSeconds(10), Cancellation);

    private async Task<MatchResponse> CreateAsync()
    {
        using var response = await _owner.PostAsJsonAsync("/api/matches/custom",
            new { gameId = _gameId, visibility = 1, password = "example", seat = 2 }, Cancellation);
        return (await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<MatchResponse>(Cancellation))!;
    }

    private async Task JoinAsync(MatchResponse room)
    {
        using var response = await _guest.PostAsJsonAsync($"/api/matches/join-by-code/{room.JoinCode}", new { type = 0 }, Cancellation);
        var started = await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<MatchResponse>(Cancellation);
        Assert.Equal(MatchStatus.Started, started!.Status);
        Assert.Equal(1, started.Revision);
    }

    private static Task MoveAsync(HubConnection connection, int column, int revision)
        => connection.InvokeAsync("SendAction", "PlacePiece", new { column }, revision, Cancellation);

    [Fact]
    public async Task Play_WhenClientMissesMoveAndWin_RecoversBothAndRejectsOldRevision()
    {
        var room = await CreateAsync();
        var lobby = Connect(_owner);
        var started = Listen(lobby, "MatchStarted");
        await lobby.StartAsync(Cancellation);
        await lobby.InvokeAsync("JoinMatchGroup", room.Id, Cancellation);
        await JoinAsync(room);
        Assert.Equal(room.Id, (await NextAsync(started)).GetProperty("matchId").GetInt32());

        var a = Connect(_owner, room.Id);
        var b = Connect(_guest, room.Id);
        var statesA = Listen(a, "StateUpdated");
        var statesB = Listen(b, "StateUpdated");
        var rejectedA = Listen(a, "ActionRejected");
        var rejectedB = Listen(b, "ActionRejected");
        var ended = Listen(b, "MatchEnded");
        await a.StartAsync(Cancellation);
        await b.StartAsync(Cancellation);
        var initial = await NextAsync(statesA);
        Assert.Equal(initial.GetRawText(), (await NextAsync(statesB)).GetRawText());
        Assert.Equal(1, initial.GetProperty("revision").GetInt32());
        await MoveAsync(a, 2, 1);
        Assert.Equal("connect-four.not_your_turn", (await NextAsync(rejectedA)).GetProperty("code").GetString());

        await a.StopAsync(Cancellation);
        await MoveAsync(b, 0, 1);
        var moved = await NextAsync(statesB);
        await a.StartAsync(Cancellation);
        Assert.Equal(moved.GetRawText(), (await NextAsync(statesA)).GetRawText());
        Assert.Equal(2, moved.GetProperty("activeSeats")[0].GetInt32());
        await MoveAsync(a, 1, 1);
        Assert.Equal(RejectionCodes.Conflict, (await NextAsync(rejectedA)).GetProperty("code").GetString());
        Assert.Equal(moved.GetRawText(), (await NextAsync(statesA)).GetRawText());
        Assert.False(rejectedB.TryRead(out _));

        for (var revision = 2; revision <= 6; revision++)
        {
            await MoveAsync(revision % 2 == 0 ? a : b, revision % 2 == 0 ? 1 : 0, revision);
            var next = await NextAsync(statesB);
            Assert.Equal(revision + 1, next.GetProperty("revision").GetInt32());
            Assert.Equal(next.GetRawText(), (await NextAsync(statesA)).GetRawText());
        }

        await a.StopAsync(Cancellation);
        await MoveAsync(b, 0, 7);
        var final = await NextAsync(statesB);
        Assert.Equal(1, (await NextAsync(ended)).GetProperty("winnerSeats")[0].GetInt32());
        await a.StartAsync(Cancellation);
        Assert.Equal(final.GetRawText(), (await NextAsync(statesA)).GetRawText());
        Assert.Equal((int)MatchStatus.Finished, final.GetProperty("status").GetInt32());
        Assert.Equal(8, final.GetProperty("revision").GetInt32());
        Assert.Equal(0, final.GetProperty("activeSeats").GetArrayLength());
        Assert.Equal(1, final.GetProperty("result").GetProperty("winnerSeats")[0].GetInt32());
    }

    private async Task<MatchResponse> DetailAsync(int matchId)
        => (await _owner.GetFromJsonAsync<MatchResponse>($"/api/matches/{matchId}", Cancellation))!;

    private async Task<MatchResponse> WaitForStatusAsync(int matchId, MatchStatus status)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        while (true)
        {
            var detail = await DetailAsync(matchId);
            if (detail.Status == status)
                return detail;
            await Task.Delay(100, deadline.Token);
        }
    }

    private async Task AssertDeniedAsync(HttpClient client, int matchId)
    {
        var connection = Connect(client, matchId);
        var states = Listen(connection, "StateUpdated");
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.Closed += _ => { closed.TrySetResult(); return Task.CompletedTask; };
        await connection.StartAsync(Cancellation);
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(5), Cancellation);
        Assert.False(states.TryRead(out _));
    }

    [Fact]
    public async Task Draw_WhenBoardFills_BothPlayersSeeSameResult()
    {
        var room = await CreateAsync();
        await JoinAsync(room);
        var a = Connect(_owner, room.Id);
        var b = Connect(_guest, room.Id);
        var statesA = Listen(a, "StateUpdated");
        var statesB = Listen(b, "StateUpdated");
        await a.StartAsync(Cancellation);
        await b.StartAsync(Cancellation);
        await NextAsync(statesA);
        await NextAsync(statesB);

        int[] columns = [
            5, 4, 6, 0, 3, 4, 1, 6, 0, 5, 6, 2, 3, 4, 4, 4, 1, 1, 6, 0, 1,
            1, 3, 3, 6, 5, 5, 5, 4, 1, 0, 6, 3, 0, 3, 5, 0, 2, 2, 2, 2, 2
        ];
        JsonElement state = default;
        for (var index = 0; index < columns.Length; index++)
        {
            await MoveAsync(index % 2 == 0 ? b : a, columns[index], index + 1);
            state = await NextAsync(statesA);
            Assert.Equal(state.GetRawText(), (await NextAsync(statesB)).GetRawText());
        }
        Assert.Equal(43, state.GetProperty("revision").GetInt32());
        Assert.Equal((int)MatchEndReason.Draw, state.GetProperty("result").GetProperty("reason").GetInt32());
        Assert.Equal(0, state.GetProperty("activeSeats").GetArrayLength());
        Assert.Empty((await DetailAsync(room.Id)).WinnerSeats);
    }

    [Fact]
    public async Task Disconnect_WhenLastTabCloses_NotifiesAndEventuallyForfeitsDespiteLobbyConnection()
    {
        var room = await CreateAsync();
        var lobby = Connect(_owner);
        await lobby.StartAsync(Cancellation);
        await lobby.InvokeAsync("JoinMatchGroup", room.Id, Cancellation);
        await JoinAsync(room);

        var b = Connect(_guest, room.Id);
        var states = Listen(b, "StateUpdated");
        var offline = Listen(b, "PlayerDisconnected");
        var online = Listen(b, "PlayerReconnected");
        await b.StartAsync(Cancellation);
        await NextAsync(states);
        var a = Connect(_owner, room.Id);
        var other = Connect(_owner, room.Id);
        var first = Listen(a, "StateUpdated");
        var second = Listen(other, "StateUpdated");
        await a.StartAsync(Cancellation);
        await other.StartAsync(Cancellation);
        await NextAsync(first);
        await NextAsync(second);
        var statusUrl = $"/api/matches/{room.Id}/reconnect-status";
        using var outsider = await GuestAsync();
        using var forbidden = await outsider.GetAsync(statusUrl, Cancellation);
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
        await other.StopAsync(Cancellation);
        _clock.Advance(61);
        await a.InvokeAsync("RequestSnapshot", Cancellation);
        await NextAsync(first);
        Assert.False(offline.TryRead(out _));
        Assert.Null((await _owner.GetFromJsonAsync<MatchReconnectStatus>(statusUrl, Cancellation))!.RemainingMs);

        await a.StopAsync(Cancellation);
        var disconnected = await NextAsync(offline);
        Assert.Equal(room.CreatorUserId, disconnected.GetProperty("userId").GetInt32());
        Assert.Equal(new MatchReconnectStatus(60000, 60000),
            await _owner.GetFromJsonAsync<MatchReconnectStatus>(statusUrl, Cancellation));
        _clock.Advance(59);
        Assert.Equal(new MatchReconnectStatus(60000, 1000),
            await _owner.GetFromJsonAsync<MatchReconnectStatus>(statusUrl, Cancellation));
        await a.StartAsync(Cancellation);
        await NextAsync(first);
        Assert.Null((await _owner.GetFromJsonAsync<MatchReconnectStatus>(statusUrl, Cancellation))!.RemainingMs);
        Assert.Equal(disconnected.GetRawText(), (await NextAsync(online)).GetRawText());
        await a.StopAsync(Cancellation);
        await NextAsync(offline);
        _clock.Advance(60);
        var final = await NextAsync(states);
        Assert.Equal((int)MatchEndReason.Abandoned, final.GetProperty("result").GetProperty("reason").GetInt32());
        Assert.Equal(1, final.GetProperty("result").GetProperty("winnerSeats")[0].GetInt32());
        var detail = await DetailAsync(room.Id);
        Assert.NotNull(detail.Participants.Single(player => player.Seat == 2).AbandonedAt);
        using var expired = await _owner.GetAsync(statusUrl, Cancellation);
        Assert.Equal(HttpStatusCode.NotFound, expired.StatusCode);
    }

    [Fact]
    public async Task Lobby_WhenNoOneSubscribes_ExpiresOnlyThatRoomAndNeverExposesBoard()
    {
        var first = await CreateAsync();
        var second = await CreateAsync();
        var lobby = Connect(_owner);
        await lobby.StartAsync(Cancellation);
        await lobby.InvokeAsync("JoinMatchGroup", first.Id, Cancellation);
        await AssertDeniedAsync(_owner, first.Id);
        _clock.Advance(120);
        Assert.Empty((await WaitForStatusAsync(second.Id, MatchStatus.Canceled)).Participants);
        Assert.Equal(MatchStatus.Pending, (await DetailAsync(first.Id)).Status);

        await lobby.InvokeAsync("LeaveMatchGroup", first.Id, Cancellation);
        _clock.Advance(120);
        Assert.Null((await WaitForStatusAsync(first.Id, MatchStatus.Canceled)).OwnerId);
        await AssertDeniedAsync(_owner, first.Id);
        await Assert.ThrowsAsync<HubException>(() => lobby.InvokeAsync("JoinMatchGroup", first.Id, Cancellation));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Disconnect_WhenAllOffline_RespectsEachDeadline(bool secondReturns)
    {
        var room = await CreateAsync();
        await JoinAsync(room);
        var a = Connect(_owner, room.Id);
        var b = Connect(_guest, room.Id);
        var states = Listen(b, "StateUpdated");
        var first = Listen(a, "StateUpdated");
        var offline = Listen(b, "PlayerDisconnected");
        await a.StartAsync(Cancellation);
        await b.StartAsync(Cancellation);
        await NextAsync(first);
        await NextAsync(states);
        await MoveAsync(b, 3, 1);
        var played = await NextAsync(states);
        await a.StopAsync(Cancellation);
        await NextAsync(offline);
        _clock.Advance(15);
        var userId = (await DetailAsync(room.Id)).Participants.Single(p => p.Seat == 1).UserId;
        var registry = _server.Services.GetRequiredService<UserConnectionRegistry>();
        await b.StopAsync(Cancellation);
        // StopAsync puede terminar antes de que el servidor registre la desconexión.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        while (registry.GetConnectionIds(userId.ToString()).Count > 0)
            await Task.Delay(10, timeout.Token);

        _clock.Advance(45);
        await AssertDeniedAsync(_owner, room.Id);
        Assert.Equal(MatchStatus.Started, (await DetailAsync(room.Id)).Status);
        if (secondReturns)
        {
            await b.StartAsync(Cancellation);
            var finish = await WaitForStatusAsync(room.Id, MatchStatus.Finished);
            Assert.Equal(MatchEndReason.Abandoned, finish.EndReason);
            Assert.Equal([1], finish.WinnerSeats);
            return;
        }

        _clock.Advance(15);

        var canceled = await WaitForStatusAsync(room.Id, MatchStatus.Canceled);
        Assert.Empty(canceled.WinnerSeats);
        Assert.All(canceled.Participants, p => Assert.Null(p.AbandonedAt));
        await b.StartAsync(Cancellation);
        var final = await NextAsync(states);
        Assert.Equal(3, final.GetProperty("revision").GetInt32());
        Assert.Equal((int)MatchStatus.Canceled, final.GetProperty("status").GetInt32());
        Assert.Equal(played.GetProperty("state").GetRawText(), final.GetProperty("state").GetRawText());
        Assert.Equal(0, final.GetProperty("activeSeats").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, final.GetProperty("result").ValueKind);
    }

    [Fact]
    public async Task Cancel_WhenAdminIsNotPlayer_NotifiesBothHubsAndDeniesAdminBoard()
    {
        var room = await CreateAsync();
        await JoinAsync(room);
        var admin = _server.CreateClient();
        await using var scope = _server.Services.CreateAsyncScope();
        var tokens = scope.ServiceProvider.GetRequiredService<TokenService>();
        var token = tokens.GenerateAccessToken(new User { Id = 500, Nickname = "admin" }, [UserRole.Admin]);
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var outsider = Connect(admin);
        await outsider.StartAsync(Cancellation);
        await Assert.ThrowsAsync<HubException>(() => outsider.InvokeAsync("JoinMatchGroup", room.Id, Cancellation));
        await AssertDeniedAsync(admin, room.Id);

        var lobby = Connect(_owner);
        var canceled = Listen(lobby, "MatchCanceled");
        await lobby.StartAsync(Cancellation);
        await lobby.InvokeAsync("JoinMatchGroup", room.Id, Cancellation);
        var game = Connect(_guest, room.Id);
        var states = Listen(game, "StateUpdated");
        var rejections = Listen(game, "ActionRejected");
        await game.StartAsync(Cancellation);
        await NextAsync(states);
        using var response = await admin.PostAsync($"/api/matches/{room.Id}/cancel", null, Cancellation);
        response.EnsureSuccessStatusCode();
        Assert.Equal(room.Id, (await NextAsync(canceled)).GetProperty("matchId").GetInt32());
        var final = await NextAsync(states);
        Assert.Equal((int)MatchStatus.Canceled, final.GetProperty("status").GetInt32());
        await MoveAsync(game, 3, 2);
        Assert.Equal(RejectionCodes.MatchNotInProgress, (await NextAsync(rejections)).GetProperty("code").GetString());
        await game.InvokeAsync("RequestSnapshot", Cancellation);
        Assert.Equal(final.GetRawText(), (await NextAsync(states)).GetRawText());
    }

    [Fact]
    public async Task Leave_WhenGameContinues_RevokesBothHubsOnAllTabsUntilFinish()
    {
        await using var context = _database.NewContext();
        var game = await context.Games.SingleAsync(Cancellation);
        game.GameModule = "test";
        game.MaxPlayers = 3;
        await context.SaveChangesAsync(Cancellation);
        var third = await GuestAsync();
        var room = await CreateAsync();
        using var joined = await third.PostAsJsonAsync($"/api/matches/{room.Id}/join",
            new { type = 0, password = "example" }, Cancellation);
        joined.EnsureSuccessStatusCode();
        await JoinAsync(room);

        var lobbies = new[] { Connect(_owner), Connect(_owner) };
        var tabs = new[] { Connect(_owner, room.Id), Connect(_owner, room.Id) };
        var updates = lobbies.Select(lobby => Listen(lobby, "MatchUpdated")).ToArray();
        var states = tabs.Select(tab => Listen(tab, "StateUpdated")).ToArray();
        var rejected = tabs.Select(tab => Listen(tab, "ActionRejected")).ToArray();
        for (var i = 0; i < 2; i++)
        {
            await lobbies[i].StartAsync(Cancellation);
            await lobbies[i].InvokeAsync("JoinMatchGroup", room.Id, Cancellation);
            await tabs[i].StartAsync(Cancellation);
            await NextAsync(states[i]);
        }

        using var leave = await _owner.DeleteAsync($"/api/matches/{room.Id}/leave", Cancellation);
        leave.EnsureSuccessStatusCode();
        Assert.Null((await DetailAsync(room.Id)).Revision);
        await AssertDeniedAsync(_owner, room.Id);
        for (var i = 0; i < 2; i++)
        {
            await Assert.ThrowsAsync<HubException>(() => lobbies[i].InvokeAsync("JoinMatchGroup", room.Id, Cancellation));
            await tabs[i].InvokeAsync("RequestSnapshot", Cancellation);
            Assert.Equal(RejectionCodes.NotParticipant, (await NextAsync(rejected[i])).GetProperty("code").GetString());
            Assert.False(updates[i].TryRead(out _));
            Assert.False(states[i].TryRead(out _));
        }

        using var finish = await third.DeleteAsync($"/api/matches/{room.Id}/leave", Cancellation);
        finish.EnsureSuccessStatusCode();
        var finalTab = Connect(_owner, room.Id);
        var final = Listen(finalTab, "StateUpdated");
        await finalTab.StartAsync(Cancellation);
        Assert.Equal((int)MatchStatus.Finished, (await NextAsync(final)).GetProperty("status").GetInt32());
        Assert.All(states, reader => Assert.False(reader.TryRead(out _)));
        Assert.All(updates, reader => Assert.False(reader.TryRead(out _)));
    }

    [Fact]
    public async Task Restart_WithActiveRooms_RestoresBoardAndGivesEveryoneFreshGracePeriod()
    {
        var room = await CreateAsync();
        await JoinAsync(room);
        var pending = await CreateAsync();
        var b = Connect(_guest, room.Id);
        var states = Listen(b, "StateUpdated");
        await b.StartAsync(Cancellation);
        await NextAsync(states);
        await MoveAsync(b, 2, 1);
        var played = await NextAsync(states);
        var authorization = _owner.DefaultRequestHeaders.Authorization;

        await b.StopAsync(Cancellation);
        await _server.DisposeAsync();
        _clock.Advance(180);
        _server = new Server(_database, _clock, _key);
        _server.UseKestrel(0);
        _owner = _server.CreateClient();
        _owner.DefaultRequestHeaders.Authorization = authorization;

        _clock.Advance(59);
        var a = Connect(_owner, room.Id);
        var restored = Listen(a, "StateUpdated");
        await a.StartAsync(Cancellation);
        Assert.Equal(played.GetRawText(), (await NextAsync(restored)).GetRawText());
        Assert.Equal(MatchStatus.Pending, (await DetailAsync(pending.Id)).Status);

        _clock.Advance(1);
        var result = await WaitForStatusAsync(room.Id, MatchStatus.Finished);
        Assert.Equal([2], result.WinnerSeats);
        _clock.Advance(60);
        await WaitForStatusAsync(pending.Id, MatchStatus.Canceled);
    }

    [Fact]
    public async Task RequestSnapshot_DuringMove_AlwaysPairsBoardWithItsRevision()
    {
        var room = await CreateAsync();
        await JoinAsync(room);
        var a = Connect(_owner, room.Id);
        var b = Connect(_guest, room.Id);
        var states = Listen(a, "StateUpdated");
        var statesB = Listen(b, "StateUpdated");
        await a.StartAsync(Cancellation);
        await b.StartAsync(Cancellation);
        await NextAsync(states);
        await NextAsync(statesB);
        for (var revision = 1; revision <= 6; revision++)
        {
            var current = revision % 2 == 1 ? b : a;
            var other = revision % 2 == 1 ? a : b;
            await Task.WhenAll(
                other.InvokeAsync("RequestSnapshot", Cancellation),
                MoveAsync(current, revision, revision));

            for (var i = 0; i < 2; i++)
            {
                var message = await NextAsync(current == b ? states : statesB);
                var seen = message.GetProperty("revision").GetInt32();
                var board = message.GetProperty("state").GetProperty("boardState");
                var pieces = board.EnumerateArray().SelectMany(row => row.EnumerateArray()).Count(cell => cell.GetInt32() > 0);
                Assert.Equal(seen - 1, pieces);
                Assert.Equal(seen % 2 == 1 ? 1 : 2, message.GetProperty("activeSeats")[0].GetInt32());
            }
            Assert.Equal(revision + 1, (await NextAsync(current == b ? statesB : states)).GetProperty("revision").GetInt32());
        }
    }
}
