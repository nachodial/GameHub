namespace GameHub.Application.Games.DTOs;

using System.Text.Json.Serialization;
using GameHub.Domain.Enums;

public record GameResponse(
    int Id,
    string Name,
    string DisplayName,
    string Slug,
    string Description,
    string Instructions,
    int MinPlayers,
    int? MaxPlayers,
    TimeSpan? MaxDuration,
    int Version,
    int EngineVersion,
    string GameModule,
    GameHostingMode HostingMode,
    string? ExternalEndpoint,
    bool Hidden,
    DateTime CreatedAt,
    IReadOnlyCollection<GameConfigurationResponse> Configurations
);

public record GameConfigurationResponse(
    int Id,
    int ConfigId,
    string Name,
    string DisplayName,
    string? Description,
    bool Required,
    string? DefaultValue,
    ConfigurationDataType DataType,
    IReadOnlyCollection<ConfigurationOptionResponse> Options
);

public record ConfigurationOptionResponse(
    int Id,
    string Name,
    string DisplayName,
    string? Description
);

public record CreateGameRequest(
    string Name,
    string DisplayName,
    string Slug,
    string Description,
    string Instructions,
    int MinPlayers,
    int? MaxPlayers,
    TimeSpan? MaxDuration,
    int Version,
    [property: JsonRequired] int EngineVersion,
    string GameModule,
    GameHostingMode HostingMode,
    string? ExternalEndpoint,
    bool Hidden,
    IReadOnlyCollection<int>? ConfigurationIds
);

public record ReplaceGameRequest(
    string Name,
    string DisplayName,
    string Slug,
    string Description,
    string Instructions,
    int MinPlayers,
    int? MaxPlayers,
    TimeSpan? MaxDuration,
    int Version,
    [property: JsonRequired] int EngineVersion,
    string GameModule,
    GameHostingMode HostingMode,
    string? ExternalEndpoint,
    bool Hidden,
    IReadOnlyCollection<int>? ConfigurationIds
);

public record UpdateGameRequest(
    string? Name,
    string? DisplayName,
    string? Slug,
    string? Description,
    string? Instructions,
    int? MinPlayers,
    int? MaxPlayers,
    TimeSpan? MaxDuration,
    int? Version,
    int? EngineVersion,
    string? GameModule,
    GameHostingMode? HostingMode,
    string? ExternalEndpoint,
    bool? Hidden
);
