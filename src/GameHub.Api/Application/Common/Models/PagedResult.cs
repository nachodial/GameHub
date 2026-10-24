namespace GameHub.Application.Common.Models;

/// <summary>
/// Resultado paginado de un listado. Se devuelve tal cual en el response.
/// </summary>
public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);

    /// <summary>
    /// Mapea los items preservando la metadata de paginación.
    /// </summary>
    public PagedResult<TOut> Map<TOut>(Func<T, TOut> selector)
        => new(Items.Select(selector).ToList(), Page, PageSize, TotalCount);
}
