namespace GameHub.Application.Matches.DTOs;

using GameHub.Domain.Enums;

public record MatchResponse(
    int Id,
    int GameId,
    string GameModule,
    int? OwnerId,
    bool IsCustomMatch,
    MatchStatus Status,
    MatchVisibility Visibility,
    string? JoinCode,
    DateTime CreatedAt,
    DateTime? EndedAt,
    IReadOnlyCollection<ParticipantResponse> Participants,
    IReadOnlyCollection<MatchConfigurationResponse> Configurations
);

public record ParticipantResponse(
    int Id,
    int UserId,
    string Nickname,
    string? Avatar,
    int? Seat,
    ParticipantType Type
);

public record MatchConfigurationResponse(
    int Id,
    int GameConfigurationId,
    int ConfigId,
    string Name,
    string Value
);

public record CreateMatchRequest(
    int GameId,
    int? OwnerUserId,
    MatchStatus Status,
    MatchVisibility Visibility,
    string? JoinCode,
    string? Password,
    IReadOnlyCollection<ParticipantRequest>? Participants,
    IReadOnlyCollection<MatchConfigurationRequest>? Configurations
);

public record CreateCustomMatchRequest(
    int GameId,
    MatchVisibility Visibility,
    string? JoinCode,
    string? Password,
    int? Seat,
    IReadOnlyCollection<MatchConfigurationRequest>? Configurations
);

public record JoinMatchRequest(
    string? JoinCode,
    string? Password,
    int? Seat,
    ParticipantType Type
);

public record ReplaceMatchRequest(
    int GameId,
    int? OwnerUserId,
    MatchStatus Status,
    MatchVisibility Visibility,
    string? JoinCode,
    string? Password,
    DateTime? EndedAt,
    IReadOnlyCollection<ParticipantRequest>? Participants,
    IReadOnlyCollection<MatchConfigurationRequest>? Configurations
);

public record UpdateMatchRequest(
    int? GameId,
    int? OwnerUserId,
    MatchStatus? Status,
    MatchVisibility? Visibility,
    string? JoinCode,
    string? Password,
    DateTime? EndedAt
);

public record ParticipantRequest(
    int UserId,
    int? Seat,
    ParticipantType Type
);

public record MatchConfigurationRequest(
    int GameConfigurationId,
    string Value
);
