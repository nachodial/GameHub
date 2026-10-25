using System;

namespace GameHub.Infrastructure.RealTime;

/// <summary>
/// Saber qué conexiones tiene cada usuario
/// </summary>
public class UserConnectionRegistry
{
    private readonly Dictionary<string, HashSet<string>> _connections = [];
    private readonly Lock _lock = new();

    public void Add(string userId, string connectionId)
    {
        lock (_lock)
        {
            if (!_connections.TryGetValue(userId, out var set))
                _connections[userId] = set = [];
            set.Add(connectionId);
        }
    }

    public void Remove(string userId, string connectionId)
    {
        lock (_lock)
        {
            if (_connections.TryGetValue(userId, out var set) && set.Remove(connectionId) && set.Count == 0)
                _connections.Remove(userId);
        }
    }

    public IReadOnlyList<string> GetConnectionIds(string userId)
    {
        lock (_lock)
            return _connections.TryGetValue(userId, out var set) ? [.. set] : [];
    }
}
