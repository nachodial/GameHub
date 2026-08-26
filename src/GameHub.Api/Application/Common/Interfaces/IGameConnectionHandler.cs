namespace GameHub.Application.Common.interfaces;

using System.Net.WebSockets;
using GameHub.Domain.Entities;

public interface IGameConnectionHandler
{
    string GameModule { get; } // debe matchear Game.GameModule
    Task HandleConnectionAsync(Match match, WebSocket socket, User user, CancellationToken ct);
}