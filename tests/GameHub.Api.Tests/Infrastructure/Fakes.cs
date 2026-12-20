namespace GameHub.Tests.Infrastructure;

using System.Text.Json;
using GameHub.Application.GameEngines;
using GameHub.Application.Matches.Services;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Domain.Matches;

/// <summary>
/// IMatchBroadcaster falso: registra las llamadas para que los tests del pipeline
/// verifiquen qué se emitió y a quién.
/// </summary>
public sealed class FakeMatchBroadcaster : IMatchBroadcaster
{
    public List<Match> StateBroadcasts { get; } = [];
    public List<Match> EndedBroadcasts { get; } = [];
    public List<(string ConnectionId, string Code, string Message)> Rejections { get; } = [];
    public List<(int MatchId, string ConnectionId)> Snapshots { get; } = [];

    public Task BroadcastStateAsync(Match match, CancellationToken ct)
    {
        StateBroadcasts.Add(match);
        return Task.CompletedTask;
    }

    public Task BroadcastEndedAsync(Match match, CancellationToken ct)
    {
        EndedBroadcasts.Add(match);
        return Task.CompletedTask;
    }

    public Task RejectAsync(string connectionId, string code, string message, CancellationToken ct)
    {
        Rejections.Add((connectionId, code, message));
        return Task.CompletedTask;
    }

    public Task SendSnapshotToConnectionAsync(int matchId, int userId, string connectionId, CancellationToken ct)
    {
        Snapshots.Add((matchId, connectionId));
        return Task.CompletedTask;
    }
}

/// <summary>
/// IInternalGame falso configurable, para probar la mecánica del pipeline sin Connect Four.
/// </summary>
public sealed class FakeInternalGame : IInternalGame
{
    private readonly Func<GameActionContext, CancellationToken, Task<GameActionOutcome>>? _handler;
    private JsonException? _jsonException;
    private Exception? _genericError;

    public Func<Match, CancellationToken, Task>? InitializeGame { get; init; }
    public bool Initialized { get; private set; }
    public bool SupportsPlayerLimits(int minimum, int? maximum) => true;
    public Func<Match, bool>? ValidateConfiguration { get; init; }
    public int[]? Seats { get; init; }

    public bool SupportsConfiguration(Match match) => ValidateConfiguration?.Invoke(match) ?? true;

    public bool IsSeatAvailable(Match match, int seat)
    {
        if (match.Participants.Any(player => player.Seat == seat))
            return false;

        return Seats?.Contains(seat) ?? (seat > 0 && !(seat > match.MaxPlayers));
    }

    public int? GetNextAvailableSeat(Match match)
    {
        if (Seats is not null)
        {
            foreach (var seat in Seats)
            {
                if (IsSeatAvailable(match, seat))
                    return seat;
            }
            return null;
        }

        for (var seat = 1; seat <= match.Participants.Count + 1; seat++)
        {
            if (IsSeatAvailable(match, seat))
                return seat;
        }
        return null;
    }

    public bool HasValidSeats(Match match) => true;
    public GameActionContext? LastAction { get; private set; }

    public FakeInternalGame(Func<GameActionContext, CancellationToken, Task<GameActionOutcome>>? handler = null)
        => _handler = handler;

    public FakeInternalGame Rejecting(string code, string message)
        => new((_, _) => Task.FromResult<GameActionOutcome>(new GameActionOutcome.Rejected(code, message)));

    public FakeInternalGame ThrowingJson()
    {
        var game = new FakeInternalGame();
        game._jsonException = new JsonException("payload roto");
        return game;
    }

    public FakeInternalGame ThrowingGeneric()
    {
        var game = new FakeInternalGame();
        game._genericError = new InvalidOperationException("boom");
        return game;
    }

    public Task InitializeAsync(Match match, CancellationToken ct)
    {
        Initialized = true;
        return InitializeGame?.Invoke(match, ct) ?? Task.CompletedTask;
    }

    public Task<GameActionOutcome> HandleActionAsync(GameActionContext ctx, CancellationToken ct)
    {
        LastAction = ctx;
        if (_jsonException is not null) return Task.FromException<GameActionOutcome>(_jsonException);
        if (_genericError is not null) return Task.FromException<GameActionOutcome>(_genericError);
        if (_handler is not null) return _handler(ctx, ct);
        return Task.FromResult<GameActionOutcome>(new GameActionOutcome.Applied(null));
    }

    public Task<MatchResult?> HandleAbandonmentAsync(Match match, Participant leavingPlayer, CancellationToken cancellationToken)
    {
        var remainingSeats = match.Participants
            .Where(player => player.Type == ParticipantType.Player && player.AbandonedAt is null)
            .Select(player => player.Seat!.Value)
            .ToArray();
        MatchResult? result = remainingSeats.Length == 1
            ? new MatchResult(MatchEndReason.Abandoned, remainingSeats)
            : null;
        return Task.FromResult(result);
    }

    public Task<GameSnapshot?> GetSnapshotAsync(Match match, CancellationToken ct)
        => Task.FromResult<GameSnapshot?>(new GameSnapshot(new { matchId = match.Id }, [1, 2]));
}
