namespace GameHub.Application.Matches.Queries;

using System.Linq.Expressions;
using GameHub.Application.Common.Models;
using GameHub.Domain.Entities;

public static class MatchQuery
{
    /// <summary>
    /// Whitelist de orden de Matches. Incluye desempate por Id para que el
    /// paginado por offset sea estable entre páginas.
    /// </summary>
    public static readonly SortMap<Match> Sort = new SortMap<Match>("-createdAt", m => m.Id)
        .Add("createdAt", m => m.CreatedAt)
        .Add("endedAt", m => m.EndedAt!)
        .Add("status", m => m.Status)
        .Add("gameId", m => m.GameId);
}
