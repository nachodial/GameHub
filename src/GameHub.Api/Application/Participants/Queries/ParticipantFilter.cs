namespace GameHub.Application.Participants.Queries;

using GameHub.Domain.Entities;
using GameHub.Domain.Enums;

/// <summary>
/// Filtros de listado de Participants. Cada campo es opcional; se combinan todos los seteados.
/// </summary>
public record ParticipantFilter(
    int? MatchId,
    int? UserId,
    ParticipantType? Type);
