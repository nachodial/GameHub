namespace GameHub.Application.Common.Models;

/// <summary>
/// Paginado, orden y búsqueda en un request de listado. Se bindea con [AsParameters]
/// sobre los query params (ej: ?page=2&pageSize=50&sort=-createdAt,status).
/// Los parámetros tienen default para que [AsParameters] no los exija.
/// </summary>
public record PageRequest(
    int Page = 1,
    int PageSize = 20,
    string? Sort = null,
    string? Search = null)
{
    public const int MaxPageSize = 100;
}
