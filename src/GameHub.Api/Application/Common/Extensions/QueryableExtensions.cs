namespace GameHub.Application.Common.Extensions;

using GameHub.Application.Common.Models;
using Microsoft.EntityFrameworkCore;

public static class QueryableExtensions
{
    /// <summary>
    /// Ordena la consulta según la whitelist del recurso. Devuelve false si aparece
    /// un campo de orden no permitido, y aplica siempre el desempate del SortMap.
    /// </summary>
    public static bool TryApplySort<T>(this IQueryable<T> query, string? sort, SortMap<T> map, out IOrderedQueryable<T> result, out string? error)
    {
        error = null;
        IOrderedQueryable<T>? ordered = null;
        var terms = SortTerms(sort, map.DefaultSort);

        foreach (var term in terms)
        {
            var descending = term.StartsWith('-');
            var name = term.TrimStart('-', '+');
            if (!map.TryGet(name, out var key))
            {
                result = null!;
                error = $"Campo de orden no válido: '{name}'. Permitidos: {string.Join(", ", map.Names)}.";
                return false;
            }

            ordered = ordered is null
                ? (descending ? query.OrderByDescending(key) : query.OrderBy(key))
                : (descending ? ordered.ThenByDescending(key) : ordered.ThenBy(key));
        }

        result = ordered!.ThenBy(map.Tiebreaker);
        return true;
    }

    /// <summary>
    /// Aplica Skip/Take sobre la consulta ya filtrada y ordenada, contando el total de resultados.
    /// Una página fuera de rango devuelve items vacíos, no error.
    /// </summary>
    public static async Task<PagedResult<T>> ToPagedAsync<T>(this IQueryable<T> query, int page, int pageSize, CancellationToken ct = default)
    {
        var total = await query.CountAsync(ct);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PagedResult<T>(items, page, pageSize, total);
    }

    /// <summary>
    /// Escapa los comodines de LIKE para que el valor de búsqueda sea literal.
    /// Usá esta salida dentro de EF.Functions.Like con el backslash como escape.
    /// </summary>
    public static string EscapeLike(string value)
        => value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    private static string[] SortTerms(string? sort, string defaultSort)
    {
        var text = string.IsNullOrWhiteSpace(sort) ? defaultSort : sort;
        var terms = text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return terms.Length == 0
            ? defaultSort.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : terms;
    }
}
