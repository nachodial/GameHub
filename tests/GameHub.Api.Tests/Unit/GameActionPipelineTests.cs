namespace GameHub.Tests.Unit;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using GameHub.Application.GameEngines;
using GameHub.Application.Realtime.Contracts;
using GameHub.Application.Realtime.DTOs;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using GameHub.Infrastructure.RealTime;
using GameHub.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>
/// Mecánica del pipeline con un juego falso: validaciones genéricas, aplicación,
/// resultado de partida, conflicto de concurrencia y excepciones → códigos core.
/// </summary>
public class GameActionPipelineTests : IAsyncLifetime
{
    private const string ConnId = "conn-1";
    private const string Module = "fake";

    private TestDb _db = null!;
    private FakeMatchBroadcaster _broadcaster = null!;
    private AppDbContext _context = null!;
    private Match _match = null!;
    private Participant[] _participants = null!;

    public async ValueTask InitializeAsync()
    {
        _db = await TestDb.CreateAsync();
        _broadcaster = new FakeMatchBroadcaster();
        _context = _db.NewContext();

        var game = new Game { Name = "fake", DisplayName = "fake", Slug = "fake", GameModule = Module, MinPlayers = 2 };
        _context.Games.Add(game);
        await _context.SaveChangesAsync();

        var users = new[] { new User { Nickname = "p1" }, new User { Nickname = "p2" }, new User { Nickname = "spectator" } };
        _context.HubUsers.AddRange(users);
        await _context.SaveChangesAsync();

        _match = new Match { GameId = game.Id, Status = MatchStatus.Started, Revision = 5 };
        var participants = new Participant[]
        {
            new() { User = users[0], UserId = users[0].Id, Type = ParticipantType.Player, Seat = 1 },
            new() { User = users[1], UserId = users[1].Id, Type = ParticipantType.Player, Seat = 2 },
            new() { User = users[2], UserId = users[2].Id, Type = ParticipantType.Spectator },
        };
        foreach (var participant in participants)
        {
            _match.Participants.Add(participant);
        }

        _participants = participants;
        _context.Matches.Add(_match);
        await _context.SaveChangesAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _context.DisposeAsync();
        await _db.DisposeAsync();
    }

    private static ClaimsPrincipal PrincipalOf(User user)
    {
        var identity = new ClaimsIdentity();
        identity.AddClaim(new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()));
        return new ClaimsPrincipal(identity);
    }

    private async Task RunAsync(
        FakeInternalGame game,
        User caller,
        JsonElement? payload = null)
    {
        var serviceProvider = new ServiceCollection()
            .AddKeyedSingleton<IInternalGame>(Module, (_, _) => game)
            .BuildServiceProvider();

        // El match se carga con el MISMO contexto del pipeline: si no, el pipeline
        // guardaría entidades no tracked (SaveChanges no haría nada).
        await using var pipelineContext = _db.NewContext();
        var match = await pipelineContext.Matches
            .Include(m => m.Game)
            .Include(m => m.Participants)
            .FirstAsync(m => m.Id == _match.Id);

        var pipeline = new GameActionPipeline(
            pipelineContext,
            serviceProvider,
            _broadcaster,
            NullLogger<GameActionPipeline>.Instance);

        await pipeline.ExecuteAsync(
            match,
            PrincipalOf(caller),
            ConnId,
            "X",
            payload ?? default(JsonElement),
            default);
    }

    // ── Validaciones genéricas ─────────────────────────────────────────────────

    [Fact]
    public async Task Execute_WhenCallerNotParticipant_RejectsWithCoreNotParticipant()
    {
        // No guarda el user: al pipeline solo le importa el id del sub del token.
        var outsider = new User { Id = 987654, Nickname = "outsider" };

        await RunAsync(new FakeInternalGame(), outsider);

        var rejection = Assert.Single(_broadcaster.Rejections);
        Assert.Equal(RejectionCodes.NotParticipant, rejection.Code);
        Assert.Equal(ConnId, rejection.ConnectionId);
        Assert.Empty(_broadcaster.StateBroadcasts);
    }

    [Fact]
    public async Task Execute_WhenNotInProgress_RejectsWithCoreMatchNotInProgress()
    {
        await _db.ExecuteAsync($"UPDATE \"Matches\" SET \"Status\" = 'Pending' WHERE \"Id\" = {_match.Id}");

        await RunAsync(new FakeInternalGame(), _participants[0].User);

        Assert.Equal(RejectionCodes.MatchNotInProgress, Assert.Single(_broadcaster.Rejections).Code);
        Assert.Empty(_broadcaster.StateBroadcasts);
    }

    [Fact]
    public async Task Execute_WhenCallerIsSpectator_RejectsWithCoreNotPlayer()
    {
        await RunAsync(new FakeInternalGame(), _participants[2].User);

        Assert.Equal(RejectionCodes.NotPlayer, Assert.Single(_broadcaster.Rejections).Code);
        Assert.Empty(_broadcaster.StateBroadcasts);
    }

    // ── Camino feliz ─────────────────────────────────────────────

    [Fact]
    public async Task Execute_WhenApplied_IncrementsRevisionAndPersistAndBroadcasts()
    {
        await RunAsync(new FakeInternalGame(), _participants[0].User);

        Assert.Empty(_broadcaster.Rejections);
        Assert.Equal(1, _broadcaster.StateBroadcasts.Count);
        Assert.Empty(_broadcaster.EndedBroadcasts);

        var reloaded = await _db.NewContext().Matches.FirstAsync(m => m.Id == _match.Id);
        Assert.Equal(6, reloaded.Revision);
    }

    [Fact]
    public async Task Execute_WhenGameEndsMatch_AppliesResultAndBroadcastsEnded()
    {
        var game = new FakeInternalGame((_, _) => Task.FromResult<GameActionOutcome>(
            new GameActionOutcome.Applied(new MatchResult(MatchEndReason.Win, [2]))));

        await RunAsync(game, _participants[0].User);

        Assert.Empty(_broadcaster.Rejections);
        var finished = await _db.NewContext().Matches.FirstAsync(m => m.Id == _match.Id);
        Assert.Equal(MatchStatus.Finished, finished.Status);
        Assert.Equal(MatchEndReason.Win, finished.EndReason);
        Assert.Equal([2], finished.WinnerSeats);
        Assert.Equal(1, _broadcaster.StateBroadcasts.Count);
        Assert.Equal(1, _broadcaster.EndedBroadcasts.Count);
    }

    // ── Rechazos del juego ───────────────────────────────────────

    [Fact]
    public async Task Execute_WhenGameRejects_PassesCodeAndMessageAndDoesNotBroadcast()
    {
        var game = new FakeInternalGame((_, _) => Task.FromResult<GameActionOutcome>(
            new GameActionOutcome.Rejected("fake.malformed", "Motivo falso")));

        await RunAsync(game, _participants[0].User);

        var rejection = Assert.Single(_broadcaster.Rejections);
        Assert.Equal(ConnId, rejection.ConnectionId);
        Assert.Equal("fake.malformed", rejection.Code);
        Assert.Equal("Motivo falso", rejection.Message);
        Assert.Empty(_broadcaster.StateBroadcasts);
    }

    [Fact]
    public async Task Execute_WhenJsonException_RejectsWithCoreInvalidPayload()
    {
        var game = new FakeInternalGame().ThrowingJson();

        await RunAsync(game, _participants[0].User);

        Assert.Equal(RejectionCodes.InvalidPayload, Assert.Single(_broadcaster.Rejections).Code);
        Assert.Empty(_broadcaster.StateBroadcasts);
    }

    [Fact]
    public async Task Execute_WhenGenericError_RejectsWithCoreInternal()
    {
        var game = new FakeInternalGame().ThrowingGeneric();

        await RunAsync(game, _participants[0].User);

        Assert.Equal(RejectionCodes.Internal, Assert.Single(_broadcaster.Rejections).Code);
    }

    [Fact]
    public async Task Execute_WhenUnknownModule_RejectsWithCoreInternal()
    {
        // No registramos el módulo "fake": GetRequiredKeyedService falla.
        var serviceProvider = new ServiceCollection().BuildServiceProvider();

        await using var pipelineContext = _db.NewContext();
        var match = await pipelineContext.Matches
            .Include(m => m.Game)
            .Include(m => m.Participants)
            .FirstAsync(m => m.Id == _match.Id);

        var pipeline = new GameActionPipeline(pipelineContext, serviceProvider, _broadcaster, NullLogger<GameActionPipeline>.Instance);

        await pipeline.ExecuteAsync(match, PrincipalOf(_participants[0].User), ConnId, "X", default(JsonElement), default);

        Assert.Equal(RejectionCodes.Internal, Assert.Single(_broadcaster.Rejections).Code);
    }

    // ── Concurrencia ─────────────────────────────────────────────

    [Fact]
    public async Task Execute_WhenConcurrentChange_RejectsWithCoreConflictWithoutBroadcast()
    {
        // "Otro escritor" toca la fila entre la lectura del pipeline y su save:
        // la revisión cambia abajo y el UPDATE del pipeline ya no matchea.
        var game = new FakeInternalGame(async (ctx, cancellationToken) =>
        {
            await _db.ExecuteAsync($"UPDATE \"Matches\" SET \"Revision\" = \"Revision\" + 7 WHERE \"Id\" = {ctx.Match.Id}");
            return new GameActionOutcome.Applied(null);
        });

        await RunAsync(game, _participants[0].User);

        var rejection = Assert.Single(_broadcaster.Rejections);
        Assert.Equal(RejectionCodes.Conflict, rejection.Code);
        Assert.Empty(_broadcaster.StateBroadcasts);
        Assert.Empty(_broadcaster.EndedBroadcasts);
    }
}
