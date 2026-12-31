namespace GameHub.Tests.Integration;

using System.Text.Json;
using System.Threading.Channels;
using GameHub.Application.Matches.DTOs;
using GameHub.Application.Realtime.Contracts;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using GameHub.Tests.Infrastructure.ConnectFourV2;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

public partial class RealtimeTests
{
    private sealed record GameClient(HubConnection Connection, ChannelReader<JsonElement> States);

    private async Task<GameClient> OpenBoardAsync(HttpClient player, int matchId)
    {
        var connection = Connect(player, matchId);
        var states = Listen(connection, "StateUpdated");
        await connection.StartAsync(Cancellation);
        return new(connection, states);
    }

    private async Task RestartWithMoveHistoryAsync()
    {
        var ownerToken = _owner.DefaultRequestHeaders.Authorization;
        var guestToken = _guest.DefaultRequestHeaders.Authorization;
        foreach (var connection in _connections)
            await connection.DisposeAsync();
        _connections.Clear();
        await _server.DisposeAsync();

        // El host normal migra el hub. El host ampliado aplica solo la migración s2.
        await using var context = _database.NewContext();
        await context.Database.MigrateAsync(Cancellation);
        Assert.Empty(await context.Database.GetPendingMigrationsAsync(Cancellation));

        _server = new Server(_database, _clock, _key, enableMoveHistory: true);
        _server.UseKestrel(0);
        _owner = _server.CreateClient();
        _owner.DefaultRequestHeaders.Authorization = ownerToken;
        _guest = _server.CreateClient();
        _guest.DefaultRequestHeaders.Authorization = guestToken;
    }

    private async Task SelectEngineAsync(int version)
    {
        await using var context = _database.NewContext();
        var game = await context.Games.SingleAsync(game => game.Id == _gameId, Cancellation);
        game.EngineVersion = version;
        await context.SaveChangesAsync(Cancellation);
    }

    private async Task<MatchResponse> StartCatalogRoomAsync(int version)
    {
        await SelectEngineAsync(version);
        var room = await CreateAsync();
        Assert.Equal(version, room.EngineVersion);
        await JoinAsync(room);
        return room;
    }

    private static void AssertBoard(JsonElement state, int revision, params int[] columns)
    {
        var board = ConnectFourEngine.InitEmptyGame();
        foreach (var column in columns)
            Assert.True(ConnectFourEngine.TryPlacePiece(board, column, board.Turn).Success);

        var snapshot = state.GetProperty("state");
        Assert.Equal(revision, state.GetProperty("revision").GetInt32());
        Assert.Equal((int)board.Turn, snapshot.GetProperty("turn").GetInt32());
        var rows = snapshot.GetProperty("boardState").Deserialize<int[][]>()!;
        Assert.Equal(board.BoardState.Length, rows.Length);
        for (var row = 0; row < rows.Length; row++)
            Assert.Equal(board.BoardState[row], rows[row]);

        var activeSeats = state.GetProperty("activeSeats").Deserialize<int[]>()!;
        if (board.Winner is { } winner)
        {
            Assert.Equal(MatchStatus.Finished, (MatchStatus)state.GetProperty("status").GetInt32());
            Assert.Empty(activeSeats);
            Assert.Equal([(int)winner], state.GetProperty("result").GetProperty("winnerSeats").Deserialize<int[]>()!);
        }
        else
        {
            Assert.Equal(MatchStatus.Started, (MatchStatus)state.GetProperty("status").GetInt32());
            Assert.Equal([(int)board.Turn], activeSeats);
        }
    }

    private async Task AssertPersistedRoomsAsync(int firstId, int secondId, int[] firstMoves, int[] secondMoves)
    {
        // Un scope nuevo obliga a leer PostgreSQL, sin reutilizar entidades de las jugadas.
        await using var scope = _server.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var first = await database.ConnectFourInstances.AsNoTracking().SingleAsync(Cancellation);
        var second = await database.Set<MoveHistory>().AsNoTracking().SingleAsync(Cancellation);
        Assert.Equal(firstId, first.MatchId);
        Assert.Equal(secondId, second.MatchId);
        var expected = ConnectFourEngine.InitEmptyGame();
        foreach (var column in firstMoves)
            Assert.True(ConnectFourEngine.TryPlacePiece(expected, column, expected.Turn).Success);
        Assert.Equal(expected.BoardState, first.BoardState);
        Assert.Equal(secondMoves, second.Columns);
        var rooms = await database.Matches.ToDictionaryAsync(room => room.Id, Cancellation);
        Assert.Equal((1, firstMoves.Length + 1), (rooms[firstId].EngineVersion, rooms[firstId].Revision));
        Assert.Equal((2, secondMoves.Length + 1), (rooms[secondId].EngineVersion, rooms[secondId].Revision));
    }

    [Fact]
    public async Task EngineUpgrade_TwoConcurrentGamesPersistInSeparateSchemasAndResumeAfterRestart()
    {
        var first = await StartCatalogRoomAsync(1);
        var redA = await OpenBoardAsync(_guest, first.Id);
        AssertBoard(await NextAsync(redA.States), 1);
        await MoveAsync(redA.Connection, 0, 1);
        AssertBoard(await NextAsync(redA.States), 2, 0);

        await using (var normal = _database.NewContext())
        {
            Assert.False(await normal.Database.SqlQuery<bool>(
                $"""SELECT to_regnamespace('connect_four_s2') IS NOT NULL AS "Value" """).SingleAsync(Cancellation));
            Assert.Equal(first.Id, (await normal.ConnectFourInstances.SingleAsync(Cancellation)).MatchId);
        }

        await RestartWithMoveHistoryAsync();
        var second = await StartCatalogRoomAsync(2);
        var yellowA = await OpenBoardAsync(_owner, first.Id);
        var redB = await OpenBoardAsync(_guest, second.Id);
        redA = await OpenBoardAsync(_guest, first.Id);
        var yellowB = await OpenBoardAsync(_owner, second.Id);
        foreach (var client in new[] { redA, yellowA })
            AssertBoard(await NextAsync(client.States), 2, 0);
        foreach (var client in new[] { redB, yellowB })
            AssertBoard(await NextAsync(client.States), 1);

        await Task.WhenAll(MoveAsync(yellowA.Connection, 1, 2), MoveAsync(redB.Connection, 6, 1));
        foreach (var client in new[] { redA, yellowA })
            AssertBoard(await NextAsync(client.States), 3, 0, 1);
        foreach (var client in new[] { redB, yellowB })
            AssertBoard(await NextAsync(client.States), 2, 6);
        await AssertPersistedRoomsAsync(first.Id, second.Id, [0, 1], [6]);

        await RestartWithMoveHistoryAsync();
        redA = await OpenBoardAsync(_guest, first.Id);
        yellowA = await OpenBoardAsync(_owner, first.Id);
        yellowB = await OpenBoardAsync(_owner, second.Id);
        redB = await OpenBoardAsync(_guest, second.Id);
        foreach (var client in new[] { redA, yellowA, redB, yellowB })
        {
            await NextAsync(client.States);
            await client.Connection.InvokeAsync("RequestSnapshot", Cancellation);
        }
        foreach (var client in new[] { redA, yellowA })
            AssertBoard(await NextAsync(client.States), 3, 0, 1);
        foreach (var client in new[] { redB, yellowB })
            AssertBoard(await NextAsync(client.States), 2, 6);

        for (var revision = 3; revision <= 7; revision++)
        {
            var redTurn = revision % 2 == 1;
            await MoveAsync(redTurn ? redA.Connection : yellowA.Connection, redTurn ? 0 : 1, revision);
            var state = await NextAsync(redA.States);
            Assert.Equal(revision + 1, state.GetProperty("revision").GetInt32());
        }
        await MoveAsync(yellowB.Connection, 5, 2);
        AssertBoard(await NextAsync(redB.States), 3, 6, 5);
        await redA.Connection.InvokeAsync("RequestSnapshot", Cancellation);
        AssertBoard(await NextAsync(redA.States), 8, 0, 1, 0, 1, 0, 1, 0);
        await AssertPersistedRoomsAsync(first.Id, second.Id, [0, 1, 0, 1, 0, 1, 0], [6, 5]);
    }

    [Fact]
    public async Task PendingRoom_AfterCatalogSwitch_UsesItsOriginalStorageAndSupportsSharedFormat()
    {
        var first = await CreateAsync();
        await RestartWithMoveHistoryAsync();
        await SelectEngineAsync(2);
        await JoinAsync(first);
        var second = await CreateAsync();
        await SelectEngineAsync(1);
        await JoinAsync(second);
        await AssertPersistedRoomsAsync(first.Id, second.Id, [], []);

        var third = await StartCatalogRoomAsync(3);
        var client = await OpenBoardAsync(_guest, third.Id);
        AssertBoard(await NextAsync(client.States), 1);
        await MoveAsync(client.Connection, 4, 1);
        AssertBoard(await NextAsync(client.States), 2, 4);
        await using var scope = _server.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var history = await database.Set<MoveHistory>().SingleAsync(item => item.MatchId == third.Id, Cancellation);
        Assert.Equal([4], history.Columns);
        Assert.Empty(await database.Database.GetPendingMigrationsAsync(Cancellation));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ConcurrentMoves_WithSameRevision_CommitOnlyOnceInEachStorageFormat(int version)
    {
        await RestartWithMoveHistoryAsync();
        var other = await StartCatalogRoomAsync(version == 1 ? 2 : 1);
        var room = await StartCatalogRoomAsync(version);
        var first = await OpenBoardAsync(_guest, room.Id);
        var second = await OpenBoardAsync(_guest, room.Id);
        var rejections = Channel.CreateUnbounded<GameClient>();
        foreach (var client in new[] { first, second })
        {
            await NextAsync(client.States);
            client.Connection.On<JsonElement>("ActionRejected", rejection =>
            {
                if (rejection.GetProperty("code").GetString() == RejectionCodes.Conflict)
                    rejections.Writer.TryWrite(client);
            });
        }

        await Task.WhenAll(MoveAsync(first.Connection, 4, 1), MoveAsync(second.Connection, 4, 1));
        var rejected = await rejections.Reader.ReadAsync(Cancellation).AsTask().WaitAsync(TimeSpan.FromSeconds(10), Cancellation);
        // El perdedor recibe tanto el broadcast como su snapshot tras el conflicto.
        AssertBoard(await NextAsync(rejected.States), 2, 4);
        AssertBoard(await NextAsync(rejected.States), 2, 4);
        if (version == 1)
            await AssertPersistedRoomsAsync(room.Id, other.Id, [4], []);
        else
            await AssertPersistedRoomsAsync(other.Id, room.Id, [], [4]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task WinningMove_WhenDatabaseRejectsCommit_RollsBackAndCanBeRetried(int version)
    {
        await RestartWithMoveHistoryAsync();
        var room = await StartCatalogRoomAsync(version);
        var red = await OpenBoardAsync(_guest, room.Id);
        var yellow = await OpenBoardAsync(_owner, room.Id);
        await NextAsync(red.States);
        for (var revision = 1; revision <= 6; revision++)
        {
            var redTurn = revision % 2 == 1;
            await MoveAsync(redTurn ? red.Connection : yellow.Connection, redTurn ? 0 : 1, revision);
            Assert.Equal(revision + 1, (await NextAsync(red.States)).GetProperty("revision").GetInt32());
        }

        // Fallar al confirmar la transacción, después de ejecutar todas las escrituras.
        await _database.ExecuteAsync("""
            CREATE FUNCTION reject_finish() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF NEW."Status" = 'Finished' THEN RAISE EXCEPTION 'fallo de prueba'; END IF;
                RETURN NULL;
            END; $$;
            CREATE CONSTRAINT TRIGGER reject_finish AFTER UPDATE ON "Matches"
                DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION reject_finish();
            """);
        await Assert.ThrowsAsync<HubException>(() => MoveAsync(red.Connection, 0, 7));
        await red.Connection.InvokeAsync("RequestSnapshot", Cancellation);
        AssertBoard(await NextAsync(red.States), 7, 0, 1, 0, 1, 0, 1);
        await _database.ExecuteAsync("""DROP TRIGGER reject_finish ON "Matches" """);
        await MoveAsync(red.Connection, 0, 7);
        AssertBoard(await NextAsync(red.States), 8, 0, 1, 0, 1, 0, 1, 0);
    }
}
