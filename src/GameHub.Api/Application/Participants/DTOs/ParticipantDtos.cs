namespace GameHub.Application.Participants.DTOs;

using GameHub.Domain.Enums;

public record ParticipantDetailsResponse(
    int Id,
    int MatchId,
    int UserId,
    string Nickname,
    int? Seat,
    ParticipantType Type,
    DateTime? AbandonedAt
);
