namespace GameHub.Application.GameConfigurations.Queries;

/// <summary>
/// Filtros de listado de GameConfigurations. Cada campo es opcional; se combinan todos los seteados.
/// </summary>
public record GameConfigurationFilter(
    int? GameId,
    int? ConfigId);
