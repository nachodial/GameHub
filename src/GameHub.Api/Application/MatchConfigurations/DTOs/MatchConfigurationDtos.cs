namespace GameHub.Application.MatchConfigurations.DTOs;

public record MatchConfigurationDetailsResponse(
    int Id,
    int MatchId,
    int GameConfigurationId,
    int ConfigId,
    string ConfigurationName,
    string Value
);

public record CreateMatchConfigurationRequest(
    int MatchId,
    int GameConfigurationId,
    string Value
);

public record ReplaceMatchConfigurationRequest(
    int MatchId,
    int GameConfigurationId,
    string Value
);

public record UpdateMatchConfigurationRequest(
    int? MatchId,
    int? GameConfigurationId,
    string? Value
);
