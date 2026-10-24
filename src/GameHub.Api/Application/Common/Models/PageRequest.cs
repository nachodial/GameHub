namespace GameHub.Application.Common.Models;

/// <summary>
/// Paginado, orden y búsqueda en un request de listado. Se bindea con [AsParameters]
/// sobre los query params (ej: ?page=2&pageSize=50&sort=-createdAt,status).
/// </summary>
public record PageRequest()
{
    public const int MaxPageSize = 100;

    public int Page = 1;
    public int PageSize = 20;
    public string? Sort = null;
    public string? Search = null;
}
