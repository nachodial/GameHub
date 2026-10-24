namespace GameHub.Application.Configuration.Queries;

using GameHub.Domain.Entities;
using GameHub.Domain.Enums;

/// <summary>
/// Filtros de listado de Configurations. Cada campo es opcional; se combinan todos los seteados.
/// </summary>
public record ConfigurationFilter(
    ConfigurationScope? Scope,
    ConfigurationDataType? DataType);
