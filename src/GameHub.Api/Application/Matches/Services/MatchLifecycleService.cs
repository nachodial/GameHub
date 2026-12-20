namespace GameHub.Application.Matches.Services;

using GameHub.Application.Common.Interfaces;
using GameHub.Application.GameEngines;
using GameHub.Application.Matches.DTOs;
using GameHub.Application.Matches.Queries;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

public sealed class MatchLifecycleService(
    AppDbContext context,
    IServiceProvider serviceProvider,
    IRealtimeNotifier realtimeNotifier,
    IMatchBroadcaster broadcaster,
    ILogger<MatchLifecycleService> logger)
{
    public async Task<MatchOperationResult> StartMatchAsync(int matchId, int userId, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var match = await LockMatchAsync(matchId, cancellationToken);
        if (match is null)
            return MatchOperationResult.Failure(MatchError.MatchNotFound);
        if (!match.IsOwner(userId))
            return MatchOperationResult.Failure(MatchError.AccessDenied);
        if (match.IsStarted)
            return MatchOperationResult.FromMatch(match, userId);
        if (!match.IsPending)
            return MatchOperationResult.Failure(MatchError.InvalidState);
        if (!match.CanStart())
            return MatchOperationResult.Failure(MatchError.NotEnoughPlayers);

        return await StartAndCommitAsync(match, userId, transaction, cancellationToken);
    }

    public async Task<MatchOperationResult> CancelMatchAsync(
        int matchId, int userId, bool isAdmin, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var match = await LockMatchAsync(matchId, cancellationToken);
        if (match is null)
            return MatchOperationResult.Failure(MatchError.MatchNotFound);
        if (match.IsClosed)
            return MatchOperationResult.Failure(MatchError.InvalidState);
        if (!isAdmin && (!match.IsPending || !match.IsOwner(userId)))
            return MatchOperationResult.Failure(MatchError.AccessDenied);

        match.CancelMatch();
        return await CommitMatchAsync(match, userId, transaction, cancellationToken);
    }

    internal async Task<MatchOperationResult> AbandonMatchAsync(
        Match match, Participant leavingPlayer, IDbContextTransaction transaction, CancellationToken cancellationToken)
    {
        var game = serviceProvider.GetGameEngine(match);
        if (game is null)
            return MatchOperationResult.Failure(MatchError.GameUnavailable);

        match.RecordAbandonment(leavingPlayer);
        var result = await game.HandleAbandonmentAsync(match, leavingPlayer, cancellationToken);
        match.ApplyGameChange(result);

        return await CommitMatchAsync(match, leavingPlayer.UserId, transaction, cancellationToken);
    }

    internal async Task<Match?> LockMatchAsync(int matchId, CancellationToken cancellationToken)
    {
        // Los participantes deben leerse después de adquirir el bloqueo.
        var lockedIds = await context.Database
            .SqlQuery<int>($"SELECT \"Id\" FROM \"Matches\" WHERE \"Id\" = {matchId} FOR UPDATE")
            .ToListAsync(cancellationToken);
        if (lockedIds.Count == 0)
            return null;

        return await LoadMatchAsync(matchId, cancellationToken);
    }

    private Task<Match> LoadMatchAsync(int matchId, CancellationToken cancellationToken)
        => context.Matches.WithDetails().WithGame().AsSplitQuery()
            .SingleAsync(match => match.Id == matchId, cancellationToken);

    internal async Task<MatchOperationResult> SaveAdmissionAsync(
        Match match, int userId, IDbContextTransaction transaction, CancellationToken cancellationToken)
    {
        if (match.IsFull)
        {
            if (!match.CanStart())
                return MatchOperationResult.Failure(MatchError.InvalidState);

            await context.SaveChangesAsync(cancellationToken);
            return await StartAndCommitAsync(match, userId, transaction, cancellationToken);
        }

        return await CommitMatchAsync(match, userId, transaction, cancellationToken);
    }

    private async Task<MatchOperationResult> StartAndCommitAsync(
        Match match, int userId, IDbContextTransaction transaction, CancellationToken cancellationToken)
    {
        var game = serviceProvider.GetGameEngine(match);
        if (game is null)
            return MatchOperationResult.Failure(MatchError.GameUnavailable);

        try
        {
            if (!game.HasValidSeats(match))
                return MatchOperationResult.Failure(MatchError.InvalidState);

            await game.InitializeAsync(match, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Falló el inicio de la partida {MatchId}", match.Id);
            // El motor no persiste. Recuperamos la plaza guardada dentro de esta transacción.
            context.ChangeTracker.Clear();
            var pendingMatch = await LoadMatchAsync(match.Id, cancellationToken);
            return await CommitMatchAsync(pendingMatch, userId, transaction, cancellationToken,
                startErrorCode: "core.initialization_failed");
        }

        match.MarkStarted();
        return await CommitMatchAsync(match, userId, transaction, cancellationToken);
    }

    internal async Task<MatchOperationResult> CommitMatchAsync(
        Match match, int userId, IDbContextTransaction transaction, CancellationToken cancellationToken,
        string? startErrorCode = null)
    {
        var priorStatus = context.Entry(match).Property(item => item.Status).OriginalValue;
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var eventName = (priorStatus, match.Status) switch
        {
            (MatchStatus.Pending, MatchStatus.Started) => "MatchStarted",
            (_, MatchStatus.Canceled) => "MatchCanceled",
            _ => "MatchUpdated"
        };
        using var notificationTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            await realtimeNotifier.SendToMatchAsync(match.Id, eventName, new { matchId = match.Id }, notificationTimeout.Token);
            if (startErrorCode is not null)
            {
                await realtimeNotifier.SendToMatchAsync(match.Id, "MatchStartFailed",
                    new { matchId = match.Id, code = startErrorCode }, notificationTimeout.Token);
            }

            if (priorStatus == MatchStatus.Started && match.Status is MatchStatus.Started or MatchStatus.Finished)
                await broadcaster.BroadcastStateAsync(match, notificationTimeout.Token);
            if (match.Status == MatchStatus.Finished)
                await broadcaster.BroadcastEndedAsync(match, notificationTimeout.Token);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "No se pudo notificar el cambio de la partida {MatchId}", match.Id);
        }

        return MatchOperationResult.FromMatch(match, userId, startErrorCode);
    }
}
