namespace GameHub.Application.Participants.Queries;

using GameHub.Application.Common.Models;
using GameHub.Domain.Entities;

public static class ParticipantQuery
{
    /// <summary>
    /// Whitelist de orden de Participants. Incluye desempate por Id para que el
    /// paginado por offset sea estable entre páginas.
    /// </summary>
    public static readonly SortMap<Participant> Sort = new SortMap<Participant>("matchId,seat", p => p.Id)
        .Add("matchId", p => p.MatchId)
        .Add("seat", p => p.Seat!)
        .Add("userId", p => p.UserId)
        .Add("type", p => p.Type);

    public static IQueryable<Participant> ApplyFilter(this IQueryable<Participant> query, ParticipantFilter filter)
    {
        if (filter.MatchId is { } matchId) query = query.Where(p => p.MatchId == matchId);
        if (filter.UserId is { } userId) query = query.Where(p => p.UserId == userId);
        if (filter.Type is { } type) query = query.Where(p => p.Type == type);

        return query;
    }
}
