namespace GameHub.Application.GameEngines;

using System.Text.Json;
using GameHub.Application.Matches.Services;
using GameHub.Application.Realtime;
using GameHub.Application.Realtime.Contracts;
using GameHub.Domain.Entities;
using GameHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

public sealed class GameActionPipeline(
    AppDbContext context,
    IServiceProvider serviceProvider,
    IMatchBroadcaster broadcaster,
    MatchPresence presence,
    ILogger<GameActionPipeline> logger)
{
    public async Task ExecuteAsync(
        Match match,
        int userId,
        string connectionId,
        int expectedRevision,
        string actionType,
        JsonElement payload,
        CancellationToken cancellationToken)
    {
        var caller = match.Participants.FirstOrDefault(participant => participant.UserId == userId);
        if (caller is null)
        {
            await broadcaster.RejectAsync(connectionId, RejectionCodes.NotParticipant, "No participás de esta partida.", cancellationToken);
            return;
        }

        if (caller.IsPlayer && (!caller.HasAbandoned || match.IsClosed) && match.Revision != expectedRevision)
        {
            await RejectConflictAsync(match.Id, userId, connectionId, cancellationToken);
            return;
        }

        if (!match.IsStarted)
        {
            await broadcaster.RejectAsync(connectionId, RejectionCodes.MatchNotInProgress, "La partida no se encuentra en curso.", cancellationToken);
            return;
        }

        if (caller.HasAbandoned)
        {
            await broadcaster.RejectAsync(connectionId, RejectionCodes.PlayerAbandoned, "Ya abandonaste la partida.", cancellationToken);
            return;
        }

        if (!caller.IsPlayer || caller.Seat is null)
        {
            await broadcaster.RejectAsync(connectionId, RejectionCodes.NotPlayer, "Los espectadores no pueden jugar.", cancellationToken);
            return;
        }

        GameActionOutcome outcome;
        try
        {
            var game = serviceProvider.GetGameEngine(match);
            if (game is null)
            {
                await broadcaster.RejectAsync(connectionId, RejectionCodes.GameUnavailable,
                    "La versión del juego no está disponible.", cancellationToken);
                return;
            }
            outcome = await game.HandleActionAsync(new(match, caller, actionType, payload), cancellationToken);
        }
        catch (JsonException)
        {
            outcome = new GameActionOutcome.Rejected(RejectionCodes.InvalidPayload, "Acción mal formada.");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Error en la acción {ActionType} de la partida {MatchId}", actionType, match.Id);
            outcome = new GameActionOutcome.Rejected(RejectionCodes.Internal, "Error interno.");
        }

        if (outcome is GameActionOutcome.Rejected rejected)
        {
            await broadcaster.RejectAsync(connectionId, rejected.Code, rejected.Message, cancellationToken);
            return;
        }

        var applied = (GameActionOutcome.Applied)outcome;

        match.ApplyGameChange(applied.Result);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            context.ChangeTracker.Clear();
            await RejectConflictAsync(match.Id, userId, connectionId, cancellationToken);
            return;
        }

        if (match.IsClosed)
            presence.Remove(match.Id);

        using var notificationTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            await broadcaster.BroadcastStateAsync(match, notificationTimeout.Token);
            if (applied.Result is not null)
                await broadcaster.BroadcastEndedAsync(match, notificationTimeout.Token);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Falló el envío de la revisión {Revision} de la partida {MatchId}", match.Revision, match.Id);
        }
    }

    private async Task RejectConflictAsync(int matchId, int userId, string connectionId, CancellationToken ct)
    {
        await broadcaster.RejectAsync(connectionId, RejectionCodes.Conflict,
            "La partida cambió mientras jugabas. Resincronizate.", ct);
        await broadcaster.SendSnapshotToConnectionAsync(matchId, userId, connectionId, ct);
    }
}
