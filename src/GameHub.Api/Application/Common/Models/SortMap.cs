namespace GameHub.Application.Common.Models;

using System.Linq.Expressions;

/// <summary>
/// Whitelist explícita de campos por los que un recurso puede ordenarse.
/// Convierte los `Expression<Func<T, object>>` en columnas transpuestas por EF,
/// y evita exponer el resto de las propiedades (ej: PasswordHash).
/// Debe declarar desempate por Id para que el paginado sea estable entre páginas.
/// </summary>
public sealed class SortMap<T>(string defaultSort, Expression<Func<T, object>> tiebreaker)
{
    private readonly Dictionary<string, Expression<Func<T, object>>> _fields = new(StringComparer.OrdinalIgnoreCase);

    public string DefaultSort { get; } = defaultSort;
    public Expression<Func<T, object>> Tiebreaker { get; } = tiebreaker;
    public IEnumerable<string> Names => _fields.Keys;

    public SortMap<T> Add(string name, Expression<Func<T, object>> key)
    {
        _fields[name] = key;
        return this;
    }

    public bool TryGet(string name, out Expression<Func<T, object>> key) => _fields.TryGetValue(name, out key!);
}
