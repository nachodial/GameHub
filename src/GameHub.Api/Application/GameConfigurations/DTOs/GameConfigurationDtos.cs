namespace GameHub.Application.GameConfigurations.DTOs;

public record GameConfigurationDetailsResponse(
    int Id,
    int GameId,
    string GameName,
    int ConfigId,
    string ConfigurationName,
    string ConfigurationDisplayName
);

public record CreateGameConfigurationRequest(int GameId, int ConfigId);

public record ReplaceGameConfigurationRequest(int GameId, int ConfigId);

public record UpdateGameConfigurationRequest(int? GameId, int? ConfigId);
