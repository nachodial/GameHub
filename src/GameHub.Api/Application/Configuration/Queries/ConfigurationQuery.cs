namespace GameHub.Application.Configuration.Queries;

using GameHub.Application.Common.Models;
using static GameHub.Application.Common.Extensions.QueryableExtensions;
using GameHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

public static class ConfigurationQuery
{
    /// <summary>
    /// Whitelist de orden de Configurations. Incluye desempate por Id para que el
    /// paginado por offset sea estable entre páginas.
    /// </summary>
    public static readonly SortMap<Configuration> Sort = new SortMap<Configuration>("scope,order", c => c.Id)
        .Add("scope", c => c.Scope)
        .Add("order", c => c.Order)
        .Add("name", c => c.Name)
        .Add("displayName", c => c.DisplayName)
        .Add("dataType", c => c.DataType)
        .Add("required", c => c.Required);

    public static IQueryable<Configuration> ApplyFilter(this IQueryable<Configuration> query, ConfigurationFilter filter)
    {
        if (filter.Scope is { } scope) query = query.Where(c => c.Scope == scope);
        if (filter.DataType is { } dataType) query = query.Where(c => c.DataType == dataType);

        return query;
    }

    /// <summary>
    /// Búsqueda por texto en Name y DisplayName. ILike es del proveedor PostgreSQL
    /// (insensible a mayúsculas) y el término se escapa para que sea literal.
    /// </summary>
    public static IQueryable<Configuration> ApplySearch(this IQueryable<Configuration> query, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
            return query;

        var term = $"%{EscapeLike(search.Trim())}%";
        return query.Where(c => EF.Functions.ILike(c.Name, term) || EF.Functions.ILike(c.DisplayName, term));
    }
}
