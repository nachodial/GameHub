using System;
using static GameHub.Application.Common.Extensions.QueryableExtensions;
using GameHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace GameHub.Application.Matches.Queries;

public static class MatchQueryExtensions
{
    public static IQueryable<Match> WithDetails(this IQueryable<Match> query)
    {
        return query.WithParticipants().WithConfigurations();
    }

    public static IQueryable<Match> WithParticipants(this IQueryable<Match> query)
    {
        return query
            .Include(match => match.Participants)
            .ThenInclude(participant => participant.User);
    }

    public static IQueryable<Match> WithConfigurations(this IQueryable<Match> query)
    {
        return query
            .Include(match => match.Configurations)
                .ThenInclude(setting => setting.GameConfiguration)
                    .ThenInclude(definition => definition.Configuration);
    }

    public static IQueryable<Match> WithGame(this IQueryable<Match> query)
    {
        return query
            .Include(match => match.Game);
    }

    public static IQueryable<Match> ApplyFilter(this IQueryable<Match> query, MatchFilter filter)
    {
        if (filter.GameId is { } gameId) query = query.Where(match => match.GameId == gameId);
        if (filter.Status is { } status) query = query.Where(match => match.Status == status);
        if (filter.Visibility is { } visibility) query = query.Where(match => match.Visibility == visibility);
        if (filter.ParticipantUserId is { } userId) query = query.Where(match => match.Participants.Any(participant => participant.UserId == userId));
        if (filter.CreatedFrom is { } createdFrom) query = query.Where(match => match.CreatedAt >= createdFrom);
        if (filter.CreatedTo is { } createdTo) query = query.Where(match => match.CreatedAt <= createdTo);

        return query;
    }

    /// <summary>
    /// Búsqueda por texto en los apodos de los participantes.
    /// El término se escapa para que se busque de forma literal (ILike es de PostgreSQL).
    /// </summary>
    public static IQueryable<Match> ApplySearch(this IQueryable<Match> query, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
            return query;

        var term = $"%{EscapeLike(search.Trim())}%";
        return query.Where(match =>
            match.Participants.Any(participant => EF.Functions.ILike(participant.User!.Nickname, term)));
    }
}