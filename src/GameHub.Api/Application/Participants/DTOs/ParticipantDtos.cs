namespace GameHub.Application.Participants.DTOs;

using GameHub.Domain.Enums;

public record ParticipantDetailsResponse(
    int Id,
    int MatchId,
    int UserId,
    string Nickname,
    int? Seat,
    ParticipantType Type
);

public record CreateParticipantRequest(
    int MatchId,
    int UserId,
    int? Seat,
    ParticipantType Type
);

public record ReplaceParticipantRequest(
    int MatchId,
    int UserId,
    int? Seat,
    ParticipantType Type
);

public record UpdateParticipantRequest(
    int? MatchId,
    int? UserId,
    int? Seat,
    ParticipantType? Type
);
