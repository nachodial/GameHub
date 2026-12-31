namespace GameHub.Tests.Integration;

using System.Text.Json;
using GameHub.Application.Games.DTOs;
using GameHub.Application.Games.Services;
using GameHub.Application.Games.Validators;
using GameHub.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

public partial class MatchFlowTests
{
    [Fact]
    public async Task ConnectFourStorageSchema_RoundTripPreservesPlayedBoardAndMatchForeignKey()
    {
        var room = await CreateRoomAsync();
        await JoinRoomAsync(room.Id, _secondId);
        await PlayMoveAsync(room.Id, _secondId, 3);

        await using var context = _database.NewContext();
        await context.Database.MigrateAsync("SeparateEngineVersion", Cancellation);
        var originalId = await context.Database.SqlQuery<int>(
            $"""SELECT "MatchId" AS "Value" FROM public."ConnectFourInstances" """).SingleAsync(Cancellation);
        Assert.Equal(room.Id, originalId);

        await context.Database.MigrateAsync(Cancellation);
        var board = await context.ConnectFourInstances.SingleAsync(Cancellation);
        Assert.Equal(room.Id, board.MatchId);
        Assert.Equal(1, board.BoardState[5][3]);
        Assert.Equal(2, (await context.Matches.SingleAsync(Cancellation)).Revision);
        var hasCascade = await context.Database.SqlQuery<bool>($"""
            SELECT EXISTS (SELECT FROM pg_constraint
                WHERE conrelid = 'connect_four_s1.instances'::regclass
                  AND confrelid = 'public."Matches"'::regclass
                  AND contype = 'f' AND confdeltype = 'c') AS "Value"
            """).SingleAsync(Cancellation);
        Assert.True(hasCascade);
        Assert.Empty(await context.Database.GetPendingMigrationsAsync(Cancellation));
    }

    [Fact]
    public async Task UpdateGame_WhenOnlyCatalogVersionChanges_BothRoomsUseSameEngine()
    {
        var original = await CreateRoomAsync();

        await using var scope = _services.CreateAsyncScope();
        var games = scope.ServiceProvider.GetRequiredService<GameService>();
        var patch = JsonSerializer.Deserialize<UpdateGameRequest>("""{"version":5}""", JsonSerializerOptions.Web)!;
        var result = await games.Update(_gameId, patch);
        var updated = Assert.IsType<GameResponse>(Assert.IsAssignableFrom<IValueHttpResult>(result).Value);
        Assert.Equal(5, updated.Version);
        Assert.Equal(1, updated.EngineVersion);

        var newer = await CreateRoomAsync();
        foreach (var room in new[] { original, newer })
        {
            var started = (await JoinRoomAsync(room.Id, _secondId)).Response!;
            Assert.Equal(room.Id == original.Id ? 1 : 5, started.GameVersion);
            Assert.Equal(1, started.EngineVersion);
            Assert.Equal(MatchStatus.Started, started.Status);
            await PlayMoveAsync(room.Id, _secondId, 0);
        }

        await using var verification = _database.NewContext();
        Assert.Equal(2, await verification.Matches.CountAsync(match => match.Revision == 2, Cancellation));
    }

    [Fact]
    public async Task CatalogWrites_ExposeAndPersistIndependentEngineVersion()
    {
        await using var scope = _services.CreateAsyncScope();
        var games = scope.ServiceProvider.GetRequiredService<GameService>();
        var create = new CreateGameRequest("example", "Example", "example", "", "", 2, 3, null,
            8, 1, "test", GameHostingMode.InProcess, null, false, null);
        var created = Assert.IsAssignableFrom<IValueHttpResult>(await games.Create(create));
        var game = Assert.IsType<GameResponse>(created.Value);
        Assert.Equal(8, game.Version);
        Assert.Equal(1, game.EngineVersion);

        var replace = new ReplaceGameRequest("example", "Example", "example", "", "", 2, 3, null,
            9, 2, "test", GameHostingMode.InProcess, null, false, null);
        var replaced = Assert.IsAssignableFrom<IValueHttpResult>(await games.Replace(game.Id, replace));
        var replacement = Assert.IsType<GameResponse>(replaced.Value);
        Assert.Equal(9, replacement.Version);
        Assert.Equal(2, replacement.EngineVersion);

        var patch = JsonSerializer.Deserialize<UpdateGameRequest>("""{"engineVersion":3}""", JsonSerializerOptions.Web)!;
        var validator = new UpdateGameRequestValidator();
        Assert.True((await validator.ValidateAsync(patch, Cancellation)).IsValid);
        Assert.False((await validator.ValidateAsync(patch with { EngineVersion = -1 }, Cancellation)).IsValid);
        await games.Update(game.Id, patch);

        await using var verification = _database.NewContext();
        var stored = await verification.Games.SingleAsync(item => item.Id == game.Id, Cancellation);
        Assert.Equal(9, stored.Version);
        Assert.Equal(3, stored.EngineVersion);
    }

    [Fact]
    public async Task SeparateEngineVersion_MigratesEachRoomFromItsOwnSavedVersion()
    {
        var room = await CreateRoomAsync();
        await using var context = _database.NewContext();
        await context.Database.MigrateAsync("FreezeMatchSettings", Cancellation);
        await context.Database.ExecuteSqlRawAsync("""UPDATE "Games" SET "Version" = 4""", Cancellation);
        await context.Database.MigrateAsync(Cancellation);

        await using var verification = _database.NewContext();
        var game = await verification.Games.SingleAsync(Cancellation);
        Assert.Equal(4, game.EngineVersion);
        var started = (await JoinRoomAsync(room.Id, _secondId)).Response!;
        Assert.Equal(1, started.GameVersion);
        Assert.Equal(1, started.EngineVersion);
        Assert.Equal(MatchStatus.Started, started.Status);
    }
}
