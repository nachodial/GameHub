namespace GameHub.Application.MatchConfigurations.DTOs;

public record MatchConfigurationDetailsResponse(
    int Id,
    int MatchId,
    int GameConfigurationId,
    int ConfigId,
    string ConfigurationName,
    string Value
);
