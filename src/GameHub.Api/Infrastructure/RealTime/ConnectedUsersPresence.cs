
namespace GameHub.Infrastructure.RealTime;

using GameHub.Presentation.RealTime;
using Microsoft.AspNetCore.SignalR;

/// <summary>
/// Contador de usuarios conectados a la app
/// </summary>
/// <param name="hubContext"></param>
public sealed class ConnectedUsersPresence(
    IHubContext<RealtimeHub> hubContext)
{
    private const string EventName = "ConnectedUsersCountUpdated";

    private readonly IHubContext<RealtimeHub> _hubContext = hubContext;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<string, HashSet<string>> _connectionsByUser = [];

    public async Task UserConnectedAsync(
        string userId,
        string connectionId,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);

        try
        {
            if (!_connectionsByUser.TryGetValue(userId, out var connections))
            {
                connections = [];
                _connectionsByUser[userId] = connections;
            }

            var wasOffline = connections.Count == 0;
            connections.Add(connectionId);

            var count = _connectionsByUser.Count;

            if (wasOffline)
            {
                await _hubContext.Clients.All.SendAsync(
                    EventName, count, cancellationToken);
            }
            else
            {
                // Una pestaña nueva necesita conocer el valor actual,
                // pero no representa un nuevo usuario conectado.
                await _hubContext.Clients.Client(connectionId).SendAsync(
                    EventName, count, cancellationToken);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UserDisconnectedAsync(
        string userId,
        string connectionId,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);

        try
        {
            if (!_connectionsByUser.TryGetValue(userId, out var connections))
                return;

            connections.Remove(connectionId);

            if (connections.Count > 0)
                return;

            _connectionsByUser.Remove(userId);

            await _hubContext.Clients.All.SendAsync(
                EventName, _connectionsByUser.Count, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }
}
