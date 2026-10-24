namespace GameHub.Application.MatchConfigurations.Queries;

/// <summary>
/// Filtros de listado de MatchConfigurations. Cada campo es opcional; se combinan todos los seteados.
/// </summary>
public record MatchConfigurationFilter(
    int? MatchId,
    int? GameConfigurationId);
