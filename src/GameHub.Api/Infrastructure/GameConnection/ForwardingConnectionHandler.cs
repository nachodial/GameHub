namespace GameHub.Infrastructure.GameConnection;

using System.Net.WebSockets;
using GameHub.Application.Common.Interfaces;
using GameHub.Domain.Entities;

public class ForwardingConnectionHandler : IGameConnectionHandler
{
    // No tiene un GameModule fijo — se resuelve distinto, ver el dispatcher abajo
    public string GameModule => throw new NotImplementedException();

    public async Task HandleConnectionAsync(Match match, WebSocket socket, User user, CancellationToken ct)
    {
        var endpoint = match.Game.ExternalEndpoint!;
        using var upstream = new ClientWebSocket();
        await upstream.ConnectAsync(new Uri(endpoint), ct);
        // proxy bidireccional: reenviar frames socket <-> upstream hasta que uno de los dos cierre
        // (podés escribir un helper genérico ProxyWebSocketAsync(a, b, ct) reutilizable)
    }
}