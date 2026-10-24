namespace GameHub.Application.GameConfigurations.Queries;

using GameHub.Application.Common.Models;
using GameHub.Domain.Entities;

public static class GameConfigurationQuery
{
    /// <summary>
    /// Whitelist de orden de GameConfigurations. Incluye desempate por Id para que el
    /// paginado por offset sea estable entre páginas.
    /// </summary>
    public static readonly SortMap<GameConfiguration> Sort = new SortMap<GameConfiguration>("gameName", gc => gc.Id)
        .Add("gameName", gc => gc.Game.Name)
        .Add("configOrder", gc => gc.Configuration.Order)
        .Add("configName", gc => gc.Configuration.Name);

    public static IQueryable<GameConfiguration> ApplyFilter(this IQueryable<GameConfiguration> query, GameConfigurationFilter filter)
    {
        if (filter.GameId is { } gameId) query = query.Where(gc => gc.GameId == gameId);
        if (filter.ConfigId is { } configId) query = query.Where(gc => gc.ConfigId == configId);

        return query;
    }
}
