namespace GameHub.Infrastructure.GameConnection;

using System.Net.WebSockets;
using System.Security.Claims;
using System.Text.Json;
using GameHub.Application.Common.Interfaces;
using GameHub.Domain.Entities;

public class ForwardingActionHandler : IGameActionHandler
{
    public Task HandleActionAsync(Match match, ClaimsPrincipal caller, string connectionId, string actionType, JsonElement payload, CancellationToken ct)
    {
        throw new NotImplementedException("Bridge hacia servidores externos — pendiente.");
    }

    // public async Task HandleConnectionAsync(Match match, WebSocket socket, User user, CancellationToken ct)
    // {
    //     var endpoint = match.Game.ExternalEndpoint!;
    //     using var upstream = new ClientWebSocket();
    //     await upstream.ConnectAsync(new Uri(endpoint), ct);
    //     // proxy bidireccional: reenviar frames socket <-> upstream hasta que uno de los dos cierre
    //     // (podés escribir un helper genérico ProxyWebSocketAsync(a, b, ct) reutilizable)
    // }
}