namespace GameHub.Application.MatchConfigurations.Queries;

using GameHub.Application.Common.Models;
using GameHub.Domain.Entities;

public static class MatchConfigurationQuery
{
    /// <summary>
    /// Whitelist de orden de MatchConfigurations. Incluye desempate por Id para que el
    /// paginado por offset sea estable entre páginas.
    /// </summary>
    public static readonly SortMap<MatchConfiguration> Sort = new SortMap<MatchConfiguration>("matchId", mc => mc.Id)
        .Add("matchId", mc => mc.MatchId)
        .Add("gameConfigurationId", mc => mc.GameConfigurationId);

    public static IQueryable<MatchConfiguration> ApplyFilter(this IQueryable<MatchConfiguration> query, MatchConfigurationFilter filter)
    {
        if (filter.MatchId is { } matchId) query = query.Where(mc => mc.MatchId == matchId);
        if (filter.GameConfigurationId is { } gameConfigurationId) query = query.Where(mc => mc.GameConfigurationId == gameConfigurationId);

        return query;
    }
}
