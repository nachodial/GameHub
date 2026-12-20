namespace GameHub.Application.MatchConfigurations.DTOs;

using GameHub.Domain.Enums;

public record MatchConfigurationDetailsResponse(
    int Id,
    int MatchId,
    int GameConfigurationId,
    int ConfigId,
    string ConfigurationName,
    string Value,
    string DisplayName,
    ConfigurationDataType DataType,
    int Order,
    string? OptionName,
    string? OptionDisplayName
);
