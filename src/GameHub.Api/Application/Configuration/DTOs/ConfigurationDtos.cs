namespace GameHub.Application.Configuration.DTOs;

using GameHub.Domain.Enums;

public record ConfigurationResponse(
    int Id,
    ConfigurationScope Scope,
    string Name,
    string DisplayName,
    string? Description,
    bool Required,
    int Order,
    string? DefaultValue,
    ConfigurationDataType DataType,
    ConfigurationValidationResponse? Validation,
    IReadOnlyCollection<ConfigurationOptionResponse> Options
);

public record ConfigurationValidationResponse(
    int? Min,
    int? Max,
    int? Step,
    string? Regex,
    int? MinLength,
    int? MaxLength
);

public record ConfigurationOptionResponse(
    int Id,
    string Name,
    string DisplayName,
    string? Description,
    int Order
);

public record CreateConfigurationRequest(
    ConfigurationScope Scope,
    string Name,
    string DisplayName,
    string? Description,
    bool Required,
    int Order,
    string? DefaultValue,
    ConfigurationDataType DataType,
    ConfigurationValidationRequest? Validation,
    IReadOnlyCollection<ConfigurationOptionRequest>? Options
);

public record ReplaceConfigurationRequest(
    ConfigurationScope Scope,
    string Name,
    string DisplayName,
    string? Description,
    bool Required,
    int Order,
    string? DefaultValue,
    ConfigurationDataType DataType,
    ConfigurationValidationRequest? Validation,
    IReadOnlyCollection<ConfigurationOptionRequest>? Options
);

public record UpdateConfigurationRequest(
    ConfigurationScope? Scope,
    string? Name,
    string? DisplayName,
    string? Description,
    bool? Required,
    int? Order,
    string? DefaultValue,
    ConfigurationDataType? DataType,
    ConfigurationValidationRequest? Validation
);

public record ConfigurationValidationRequest(
    int? Min,
    int? Max,
    int? Step,
    string? Regex,
    int? MinLength,
    int? MaxLength
);

public record ConfigurationOptionRequest(
    string Name,
    string DisplayName,
    string? Description,
    int Order
);
