namespace GameHub.Application.Games.Queries;

using GameHub.Domain.Entities;
using GameHub.Domain.Enums;

/// <summary>
/// Filtros de listado de Games. Cada campo es opcional; se combinan todos los seteados.
/// </summary>
public record GameFilter(
    GameHostingMode? HostingMode,
    bool? Hidden);
