namespace GameHub.Infrastructure.GameConnection;

using System.Net.WebSockets;
using GameHub.Application.Common.interfaces;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;

public class GameConnectionDispatcher
{
    private readonly Dictionary<string, IGameConnectionHandler> _internalHandlers;
    private readonly ForwardingConnectionHandler _forwarder;

    public GameConnectionDispatcher(IEnumerable<IGameConnectionHandler> handlers, ForwardingConnectionHandler forwarder)
    {
        _internalHandlers = handlers.ToDictionary(h => h.GameModule);
        _forwarder = forwarder;
    }

    public Task DispatchAsync(Match match, WebSocket socket, User user, CancellationToken ct) =>
        match.Game.HostingMode switch
        {
            GameHostingMode.InProcess => _internalHandlers.TryGetValue(match.Game.GameModule, out var h)
                ? h.HandleConnectionAsync(match, socket, user, ct)
                : throw new NotSupportedException($"No hay handler interno registrado para '{match.Game.GameModule}'."),
            GameHostingMode.ExternalService => _forwarder.HandleConnectionAsync(match, socket, user, ct),
            _ => throw new NotSupportedException(match.Game.HostingMode.ToString())
        };
}