namespace GameHub.Application.Matches.DTOs;

using System.Text.Json.Serialization;
using GameHub.Domain.Enums;

public record MatchResponse(
    int Id,
    int GameId,
    string GameModule,
    int GameVersion,
    int EngineVersion,
    int MinPlayers,
    int? MaxPlayers,
    TimeSpan? MaxDuration,
    int? OwnerId,
    int? CreatorUserId,
    int? Revision,
    MatchEndReason? EndReason,
    int[] WinnerSeats,
    bool IsCustomMatch,
    MatchStatus Status,
    MatchVisibility Visibility,
    string? JoinCode,
    DateTime CreatedAt,
    DateTime? EndedAt,
    IReadOnlyCollection<ParticipantResponse> Participants,
    IReadOnlyCollection<MatchConfigurationResponse> Configurations
)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StartErrorCode { get; init; }
}

public record ParticipantResponse(
    int Id,
    int UserId,
    string Nickname,
    string? Avatar,
    int? Seat,
    ParticipantType Type,
    DateTime? AbandonedAt
);

public record MatchConfigurationResponse(
    int Id,
    int GameConfigurationId,
    int ConfigId,
    string Name,
    string Value,
    string DisplayName,
    ConfigurationDataType DataType,
    int Order,
    string? OptionName,
    string? OptionDisplayName
);

public record CreateCustomMatchRequest(
    int GameId,
    MatchVisibility Visibility,
    string? Password,
    int? Seat,
    IReadOnlyCollection<MatchConfigurationRequest>? Configurations
);

public record JoinMatchRequest(
    string? Password,
    int? Seat,
    ParticipantType Type
);

public record MatchConfigurationRequest(
    int GameConfigurationId,
    string Value
);
