namespace GameHub.Infrastructure.RealTime;

using System.Data;
using GameHub.Application.Common.Interfaces;
using GameHub.Application.GameEngines;
using GameHub.Application.Matches.Services;
using GameHub.Application.Realtime.Contracts;
using GameHub.Application.Realtime.DTOs;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Domain.Matches;
using GameHub.Infrastructure.Data;
using GameHub.Presentation.RealTime;
using GameHub.Presentation.RealTime.Methods;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

public sealed class MatchBroadcaster(
    IHubContext<MatchHub> hub,
    IServiceProvider services,
    AppDbContext context,
    IRealtimeNotifier realtime,
    ILogger<MatchBroadcaster> logger) : IMatchBroadcaster
{
    public Task<GameStateUpdatedDTO?> BuildMatchStateAsync(Match match, CancellationToken ct)
        => BuildMatchStateAsync(match, services.GetGameEngine(match), ct);

    private static async Task<GameStateUpdatedDTO?> BuildMatchStateAsync(Match match, IInternalGame? game, CancellationToken ct)
    {
        if (game is null || match.IsPending || (match.Status == MatchStatus.Canceled && match.Revision == 0))
            return null;

        var snapshot = await game.GetSnapshotAsync(match, ct);
        if (snapshot is null)
            return null;

        MatchResult? result = match.Status == MatchStatus.Finished && match.EndReason is { } reason
            ? new(reason, match.WinnerSeats)
            : null;
        var abandonedSeats = match.Participants
            .Where(player => player.HasAbandoned && player.Seat.HasValue)
            .Select(player => player.Seat!.Value);
        var activeSeats = match.IsClosed ? [] : snapshot.ActiveSeats.Except(abandonedSeats).ToArray();
        return new(match.Status, match.Revision, snapshot.State, activeSeats, result);
    }

    // La partida y las tablas del motor se leen en la misma vista de PostgreSQL.
    // Terminar la transacción antes de esperar a SignalR.
    private async Task<(GameStateUpdatedDTO? State, string? Error)> ReadStateAsync(
        int matchId, int? userId, CancellationToken ct)
    {
        context.ChangeTracker.Clear();
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var match = await context.Matches.Include(m => m.Participants).Include(m => m.Configurations)
            .AsSplitQuery().SingleOrDefaultAsync(m => m.Id == matchId, ct);
        if (match is null || (userId.HasValue && !match.Participants.Any(p =>
            p.UserId == userId && p.IsPlayer && (!p.HasAbandoned || match.IsClosed))))
            return (null, RejectionCodes.NotParticipant);

        if (services.GetGameEngine(match) is not { } game)
            return (null, RejectionCodes.GameUnavailable);

        var state = await BuildMatchStateAsync(match, game, ct);
        await transaction.CommitAsync(ct);
        return state is null ? (null, RejectionCodes.Internal) : (state, null);
    }

    public async Task BroadcastStateAsync(Match match, CancellationToken ct)
    {
        var (state, error) = await ReadStateAsync(match.Id, null, ct);
        if (state is null)
        {
            logger.LogWarning("No se pudo leer la partida {MatchId}: {Error}", match.Id, error);
            return;
        }

        // Una escritura posterior ya tiene su propia notificación.
        if (state.Revision == match.Revision)
            await hub.Clients.Group(RealtimeGroups.Match(match.Id)).SendAsync(ClientMethod.StateUpdated.Value, state, ct);
    }

    public async Task BroadcastEndedAsync(Match match, CancellationToken ct)
    {
        if (match.Status != MatchStatus.Finished || match.EndReason is not { } reason)
            return;

        await realtime.SendToMatchAsync(match.Id, "MatchUpdated", new { matchId = match.Id }, ct);
        await hub.Clients.Group(RealtimeGroups.Match(match.Id))
            .SendAsync(ClientMethod.MatchEnded.Value, new MatchResult(reason, match.WinnerSeats), ct);
    }

    public Task RejectAsync(string connectionId, string code, string message, CancellationToken ct)
        => hub.Clients.Client(connectionId).SendAsync(ClientMethod.ActionRejected.Value, new ActionRejection(code, message), ct);

    public async Task SendSnapshotToConnectionAsync(int matchId, int userId, string connectionId, CancellationToken ct)
    {
        try
        {
            var (state, error) = await ReadStateAsync(matchId, userId, ct);
            if (state is not null)
            {
                await hub.Clients.Client(connectionId).SendAsync(ClientMethod.StateUpdated.Value, state, ct);
                return;
            }

            await RejectAsync(connectionId, error!, "No se pudo recuperar el estado de la partida.", ct);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Falló la lectura de la partida {MatchId}", matchId);
            await RejectAsync(connectionId, RejectionCodes.Internal, "No se pudo recuperar el estado de la partida.", ct);
        }
    }
}
