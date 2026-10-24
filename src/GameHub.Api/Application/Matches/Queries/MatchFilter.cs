namespace GameHub.Application.Matches.Queries;

using GameHub.Domain.Entities;
using GameHub.Domain.Enums;

/// <summary>
/// Filtros de listado de Matches. Cada campo es opcional; se combinan todos los seteados.
/// </summary>
public record MatchFilter(
    int? GameId,
    MatchStatus? Status,
    MatchVisibility? Visibility,
    int? ParticipantUserId,
    DateTime? CreatedFrom,
    DateTime? CreatedTo);
