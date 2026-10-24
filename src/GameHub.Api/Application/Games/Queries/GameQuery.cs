namespace GameHub.Application.Games.Queries;

using GameHub.Application.Common.Models;
using static GameHub.Application.Common.Extensions.QueryableExtensions;
using GameHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

public static class GameQuery
{
    /// <summary>
    /// Whitelist de orden de Games. Incluye desempate por Id para que el
    /// paginado por offset sea estable entre páginas.
    /// </summary>
    public static readonly SortMap<Game> Sort = new SortMap<Game>("name", g => g.Id)
        .Add("name", g => g.Name)
        .Add("displayName", g => g.DisplayName)
        .Add("slug", g => g.Slug)
        .Add("version", g => g.Version)
        .Add("createdAt", g => g.CreatedAt)
        .Add("hostingMode", g => g.HostingMode)
        .Add("minPlayers", g => g.MinPlayers)
        .Add("maxPlayers", g => g.MaxPlayers!);

    public static IQueryable<Game> ApplyFilter(this IQueryable<Game> query, GameFilter filter)
    {
        if (filter.HostingMode.HasValue)
            query = query.Where(g => g.HostingMode == filter.HostingMode);

        if (filter.Hidden.HasValue)
            query = query.Where(g => g.Hidden == filter.Hidden);

        return query;
    }

    /// <summary>
    /// Búsqueda por texto en Name y DisplayName. ILike es del proveedor PostgreSQL
    /// (insensible a mayúsculas) y el término se escapa para que sea literal.
    /// </summary>
    public static IQueryable<Game> ApplySearch(this IQueryable<Game> query, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
            return query;

        var term = $"%{EscapeLike(search.Trim())}%";
        return query.Where(g => EF.Functions.ILike(g.Name, term) || EF.Functions.ILike(g.DisplayName, term));
    }
}
