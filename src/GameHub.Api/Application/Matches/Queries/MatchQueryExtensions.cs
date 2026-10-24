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
            .Include(m => m.Participants)
            .ThenInclude(p => p.User);
    }

    public static IQueryable<Match> WithConfigurations(this IQueryable<Match> query)
    {
        return query
            .Include(m => m.Configurations)
                .ThenInclude(mc => mc.GameConfiguration)
                    .ThenInclude(gc => gc.Configuration);
    }

    public static IQueryable<Match> WithGame(this IQueryable<Match> query)
    {
        return query
            .Include(m => m.Game);
    }

    public static IQueryable<Match> ApplyFilter(this IQueryable<Match> query, MatchFilter filter)
    {
        if (filter.GameId is { } gameId) query = query.Where(m => m.GameId == gameId);
        if (filter.Status is { } status) query = query.Where(m => m.Status == status);
        if (filter.Visibility is { } visibility) query = query.Where(m => m.Visibility == visibility);
        if (filter.ParticipantUserId is { } userId) query = query.Where(m => m.Participants.Any(p => p.UserId == userId));
        if (filter.CreatedFrom is { } createdFrom) query = query.Where(m => m.CreatedAt >= createdFrom);
        if (filter.CreatedTo is { } createdTo) query = query.Where(m => m.CreatedAt <= createdTo);

        return query;
    }

    /// <summary>
    /// Búsqueda por texto en el código de invitación y en los apodos de los participantes.
    /// El término se escapa para que se busque de forma literal (ILike es de PostgreSQL).
    /// </summary>
    public static IQueryable<Match> ApplySearch(this IQueryable<Match> query, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
            return query;

        var term = $"%{EscapeLike(search.Trim())}%";
        return query.Where(m =>
            EF.Functions.ILike(m.JoinCode, term) ||
            m.Participants.Any(p => EF.Functions.ILike(p.User!.Nickname, term)));
    }
}