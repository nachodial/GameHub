namespace GameHub.Application.Matches.Services;

using GameHub.Application.Common.Interfaces;
using GameHub.Application.GameEngines;
using GameHub.Application.Matches.DTOs;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

public sealed class MatchParticipationService(
    AppDbContext context,
    MatchLifecycleService lifecycle,
    IServiceProvider serviceProvider,
    IMatchGroupManager groupManager,
    IPasswordHasher<Game> passwordHasher)
{
    public Task<MatchOperationResult> JoinByIdAsync(
        int matchId, JoinMatchRequest request, int userId, CancellationToken cancellationToken)
        => JoinMatchAsync(matchId, null, request, userId, cancellationToken);

    public async Task<MatchOperationResult> JoinByCodeAsync(
        string joinCode, JoinMatchRequest request, int userId, CancellationToken cancellationToken)
    {
        var matchId = await context.Matches
            .Where(match => match.JoinCode == joinCode)
            .Select(match => (int?)match.Id)
            .SingleOrDefaultAsync(cancellationToken);

        if (matchId is null)
            return MatchOperationResult.Failure(MatchError.MatchNotFound);

        return await JoinMatchAsync(matchId.Value, joinCode, request, userId, cancellationToken);
    }

    private async Task<MatchOperationResult> JoinMatchAsync(
        int matchId, string? joinCode, JoinMatchRequest request, int userId, CancellationToken cancellationToken)
    {
        if (request.Type != ParticipantType.Player)
            return MatchOperationResult.Failure(MatchError.InvalidSettings);

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var match = await lifecycle.LockMatchAsync(matchId, cancellationToken);
        if (match is null || (joinCode is not null && match.JoinCode != joinCode))
            return MatchOperationResult.Failure(MatchError.MatchNotFound);

        if (match.Participants.Any(player => player.UserId == userId))
            return MatchOperationResult.FromMatch(match, userId);
        if (!match.IsPending)
            return MatchOperationResult.Failure(MatchError.InvalidState);
        if (joinCode is null && match.Visibility == MatchVisibility.Private && !PasswordMatches(match, request.Password))
            return MatchOperationResult.Failure(MatchError.InvalidPassword);

        var user = await context.HubUsers.FindAsync([userId], cancellationToken);
        if (user is null)
            return MatchOperationResult.Failure(MatchError.UserNotFound);
        var engine = serviceProvider.GetGameEngine(match);
        if (engine is null)
            return MatchOperationResult.Failure(MatchError.GameUnavailable);
        if (match.AddPlayer(user, engine, request.Seat) is null)
            return MatchOperationResult.Failure(MatchError.SeatUnavailable);

        return await lifecycle.SaveAdmissionAsync(match, userId, transaction, cancellationToken);
    }

    private bool PasswordMatches(Match match, string? password)
    {
        if (string.IsNullOrEmpty(password) || match.PasswordHash is null)
            return false;

        return passwordHasher.VerifyHashedPassword(match.Game, match.PasswordHash, password) != PasswordVerificationResult.Failed;
    }

    public async Task<MatchOperationResult> LeaveMatchAsync(int matchId, int userId, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var match = await lifecycle.LockMatchAsync(matchId, cancellationToken);
        var participant = match?.Participants.SingleOrDefault(player => player.UserId == userId);
        if (match is null || participant is null)
            return MatchOperationResult.Failure(MatchError.MatchNotFound);
        if (participant.HasAbandoned || match.IsClosed)
            return MatchOperationResult.FromMatch(match, userId);

        if (match.IsStarted && participant.IsPlayer)
            return await lifecycle.AbandonMatchAsync(match, participant, transaction, cancellationToken);

        match.RemoveParticipant(participant);
        var result = await lifecycle.CommitMatchAsync(match, userId, transaction, cancellationToken);
        await groupManager.RemoveUserFromMatchAsync(userId, matchId);
        return result;
    }
}
