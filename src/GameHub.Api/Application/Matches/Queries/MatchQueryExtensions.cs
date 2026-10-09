using System;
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
        return query.Include(m => m.Participants);
    }

    public static IQueryable<Match> WithConfigurations(this IQueryable<Match> query)
    {
        return query
            .Include(m => m.Configurations)
                .ThenInclude(mc => mc.GameConfiguration)
                    .ThenInclude(gc => gc.Configuration);
    }
}