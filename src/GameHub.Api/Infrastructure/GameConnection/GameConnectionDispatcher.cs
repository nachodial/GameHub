namespace GameHub.Infrastructure.GameConnection;

using System.Net.WebSockets;
using GameHub.Application.Common.Interfaces;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;

public class GameConnectionDispatcher
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ForwardingConnectionHandler _forwarder;

    public GameConnectionDispatcher(IServiceProvider serviceProvider, ForwardingConnectionHandler forwarder)
    {
        _serviceProvider = serviceProvider;
        _forwarder = forwarder;
    }

    public Task DispatchAsync(Match match, WebSocket socket, User user, CancellationToken ct)
    {
        if (match.Game.HostingMode == GameHostingMode.ExternalService)
            return _forwarder.HandleConnectionAsync(match, socket, user, ct);

        var handler = _serviceProvider.GetKeyedService<IGameConnectionHandler>(match.Game.GameModule)
            ?? throw new NotSupportedException($"No hay handler interno registrado para '{match.Game.GameModule}'.");

        return handler.HandleConnectionAsync(match, socket, user, ct);
    }
}