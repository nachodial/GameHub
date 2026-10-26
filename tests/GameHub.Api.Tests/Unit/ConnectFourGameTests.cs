namespace GameHub.Tests.Unit;

using System.Text.Json;
using GameHub.Application.GameEngines;
using GameHub.Application.GameEngines.ConnectFour;
using GameHub.Application.GameEngines.ConnectFour.DTOs;
using GameHub.Application.Realtime.Contracts;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Domain.Enums.Games;
using GameHub.Infrastructure.Data;
using GameHub.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// El tablero cruza contextos de EF: el motor reasigna <c>BoardState</c> por
/// referencia (copia + reasignación en <c>TryPlacePiece</c>) y EF lo emite en el
/// UPDATE con su comparador por defecto. Cada aserción recarga el estado con
/// contextos Npgsql frescos para probar la persistencia real, no el objeto en memoria.
/// </summary>
public class ConnectFourGameTests : IAsyncLifetime
{
    private static GameActionContext ActionCtx(Match match, Participant caller, JsonElement payload) =>
        new(match, caller, "PlacePiece", payload);

    private Game _gameEntity = null!;
    private TestDb _db = null!;

    public async ValueTask InitializeAsync()
    {
        _db = await TestDb.CreateAsync();
        await using var setup = _db.NewContext();
        _gameEntity = new Game
        {
            Name = "c4",
            DisplayName = "c4",
            Slug = "c4",
            GameModule = "connect-four",
            MinPlayers = 2,
            MaxPlayers = 2,
            HostingMode = GameHostingMode.InProcess
        };
        setup.Games.Add(_gameEntity);
        await setup.SaveChangesAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _db.DisposeAsync();
    }

    private ConnectFourGame NewGame() => new(_db.NewContext());

    /// <summary>
    /// Crea la partida Started (con estado inicializado y guardado) y devuelve la
    /// match recién cargada de BD con sus participantes.
    /// </summary>
    private async Task<(Match Match, Participant Red, Participant Yellow)> CreateStartedMatchAsync()
    {
        await using var setup = _db.NewContext();

        var users = new[] { new User { Nickname = "red" }, new User { Nickname = "yellow" } };
        setup.HubUsers.AddRange(users);
        await setup.SaveChangesAsync();

        var match = new Match { Game = _gameEntity, Status = MatchStatus.Pending };
        setup.Entry(_gameEntity).State = EntityState.Unchanged; // ya existe: evita INSERT duplicado
        var red = new Participant { User = users[0], UserId = users[0].Id, Type = ParticipantType.Player, Seat = 1 };
        var yellow = new Participant { User = users[1], UserId = users[1].Id, Type = ParticipantType.Player, Seat = 2 };
        match.Participants.Add(red);
        match.Participants.Add(yellow);
        setup.Matches.Add(match);

        var game = new ConnectFourGame(setup); // mismo contexto: la instancia se guarda con el status
        await game.InitializeAsync(match, default); match.Status = MatchStatus.Started;
        match.Revision = 1;
        await setup.SaveChangesAsync(); // instancia + status en la misma transacción
        setup.ChangeTracker.Clear();

        var reloaded = await _db.NewContext().Matches
            .Include(m => m.Game)
            .Include(m => m.Participants)
            .FirstAsync(m => m.Id == match.Id);

        return (reloaded, reloaded.Participants.First(p => p.Seat == 1), reloaded.Participants.First(p => p.Seat == 2));
    }

    [Fact]
    public async Task Initialize_PersistsEmptyInstanceWithSeatOneTurn()
    {
        var (match, _, _) = await CreateStartedMatchAsync();

        await using var context = _db.NewContext();
        var instance = await context.ConnectFourInstances.FindAsync(match.Id);

        Assert.NotNull(instance);
        Assert.All(instance!.BoardState.SelectMany(r => r), cell => Assert.Equal(0, cell));
        Assert.Equal(PlayerColor.Red, instance.Turn); // Turn inicial = asiento 1 (red)
    }

    [Fact]
    public async Task Move_PersistsBoardStateAcrossReload()
    {
        var (match, red, _) = await CreateStartedMatchAsync();

        await using var writer = _db.NewContext();
        var game = new ConnectFourGame(writer);

        var outcome = await game.HandleActionAsync(
            ActionCtx(match, red, JsonSerializer.SerializeToElement(new { column = 3 })), default);

        Assert.IsType<GameActionOutcome.Applied>(outcome);
        match.Revision++;
        await writer.SaveChangesAsync(); // como hace el pipeline tras un Applied

        // Recarga desde BD con contexto fresco: el tablero reasignado por
        // referencia debe salir en el UPDATE.
        var reloaded = await NewGame().GetSnapshotAsync(match, default);
        Assert.NotNull(reloaded);

        var state = (ConnectFourStateDto)reloaded!.State;
        Assert.Equal(1, state.BoardState[5][3]);
        Assert.Equal(PlayerColor.Yellow, state.Turn);
    }

    [Fact]
    public async Task Move_TurnSwapsBetweenSeatsAndBothMovesPersist()
    {
        var (match, red, yellow) = await CreateStartedMatchAsync();

        await using var writer = _db.NewContext();
        var game = new ConnectFourGame(writer);

        var first = await game.HandleActionAsync(
            ActionCtx(match, red, JsonSerializer.SerializeToElement(new { column = 0 })), default);
        Assert.IsType<GameActionOutcome.Applied>(first);
        match.Revision++;
        await writer.SaveChangesAsync();

        var second = await game.HandleActionAsync(
            ActionCtx(match, yellow, JsonSerializer.SerializeToElement(new { column = 1 })), default);
        Assert.IsType<GameActionOutcome.Applied>(second);
        match.Revision++;
        await writer.SaveChangesAsync();

        var reloaded = await NewGame().GetSnapshotAsync(match, default);
        var state = (ConnectFourStateDto)reloaded!.State;
        Assert.Equal(1, state.BoardState[5][0]);
        Assert.Equal(2, state.BoardState[5][1]);
        Assert.Equal(PlayerColor.Red, state.Turn); // volvió el turno al asiento 1
        Assert.Equal([1], reloaded.ActiveSeats);    // asiento con turno activo = 1
    }

    [Fact]
    public async Task HandleAction_WhenPayloadIsMissingColumn_RejectsWithCoreInvalidPayload()
    {
        var (match, red, _) = await CreateStartedMatchAsync();
        var game = NewGame();

        var empty = await game.HandleActionAsync(ActionCtx(match, red, JsonSerializer.SerializeToElement(new { })), default);
        Assert.Equal(RejectionCodes.InvalidPayload, Assert.IsType<GameActionOutcome.Rejected>(empty).Code);

        var nullPayload = await game.HandleActionAsync(
            ActionCtx(match, red, JsonSerializer.Deserialize<JsonElement>("null")), default);
        Assert.Equal(RejectionCodes.InvalidPayload, Assert.IsType<GameActionOutcome.Rejected>(nullPayload).Code);
    }

    [Fact]
    public async Task HandleAction_WhenActionIsNotPlacePiece_RejectsWithCoreUnknownAction()
    {
        var (match, red, _) = await CreateStartedMatchAsync();
        var game = NewGame();

        var outcome = await game.HandleActionAsync(
            new GameActionContext(match, red, "SpinWheel", JsonSerializer.SerializeToElement(new { })), default);

        Assert.Equal("core.unknown_action", Assert.IsType<GameActionOutcome.Rejected>(outcome).Code);
    }

    [Fact]
    public async Task HandleAction_WhenColumnIsOutOfRange_RejectsWithConnectFourInvalidColumn()
    {
        var (match, red, _) = await CreateStartedMatchAsync();
        var game = NewGame();

        var outcome = await game.HandleActionAsync(
            ActionCtx(match, red, JsonSerializer.SerializeToElement(new { column = 7 })), default);

        Assert.Equal(ConnectFourCodes.InvalidColumn, Assert.IsType<GameActionOutcome.Rejected>(outcome).Code);
    }

    [Fact]
    public async Task Snapshot_WhenNoInstanceExists_ReturnsNull()
    {
        await using var setup = _db.NewContext();
        var match = new Match { Game = _gameEntity, Status = MatchStatus.Started };
        setup.Entry(_gameEntity).State = EntityState.Unchanged;
        setup.Matches.Add(match);
        await setup.SaveChangesAsync();

        var game = NewGame();
        Assert.Null(await game.GetSnapshotAsync(match, default));
    }

    [Fact]
    public async Task Move_WhenConcurrentChange_IsRejectedByRevisionToken()
    {
        // Sin token de concurrencia activo, dos escrituras simultáneas sobre la match
        // se aceptarían en silencio. La otra escritura se simula con SQL directo.
        var (match, red, yellow) = await CreateStartedMatchAsync();

        // Primera jugada aplicada y persistida (como haría el pipeline).
        await using var writer = _db.NewContext();
        var game = new ConnectFourGame(writer);

        var outcome = await game.HandleActionAsync(
            ActionCtx(match, red, JsonSerializer.SerializeToElement(new { column = 1 })), default);
        Assert.IsType<GameActionOutcome.Applied>(outcome);
        await writer.SaveChangesAsync();

        // El contexto "viejo" carga la partida ANTES del cambio concurrente: así su
        // Revision original apunta al valor previo y EF detecta el conflicto al guardar.
        await using var stale = _db.NewContext();
        var match2 = await stale.Matches.Include(m => m.Game).Include(m => m.Participants)
            .FirstAsync(m => m.Id == match.Id);

        // Cambio concurrente simulado con SQL directo: sube el token por encima del
        // valor que el contexto viejo tiene como original.
        await _db.ExecuteAsync($"UPDATE \"Matches\" SET \"Revision\" = \"Revision\" + 3 WHERE \"Id\" = {match.Id}");

        var game2 = new ConnectFourGame(stale);

        // Desde el punto de vista del motor la jugada es válida (ahora es el turno
        // de yellow); la detección del cambio concurrente queda en el token de EF.
        var outcome2 = await game2.HandleActionAsync(
            ActionCtx(match2, yellow, JsonSerializer.SerializeToElement(new { column = 0 })), default);
        Assert.IsType<GameActionOutcome.Applied>(outcome2);
        match2.Revision++;

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => stale.SaveChangesAsync());
    }
}
