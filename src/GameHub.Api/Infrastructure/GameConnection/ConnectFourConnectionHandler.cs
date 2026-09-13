namespace GameHub.Infrastructure.GameConnection;

using System.Net.WebSockets;
using GameHub.Application.Common.Interfaces;
using GameHub.Domain.Constants;
using GameHub.Domain.Entities;

public class ConnectFourConnectionHandler : IGameConnectionHandler
{
    public const string GameModuleKey = GameModuleKeys.ConnectFour;
    public string GameModule => GameModuleKey;

    public async Task HandleConnectionAsync(Match match, WebSocket socket, User user, CancellationToken ct)
    {
        // lee jugadas del socket, aplica reglas de Connect Four sobre ConnectFourInstance.BoardState,
        // persiste, y transmite el nuevo estado a los demás sockets conectados a esa instancia
        // (vía un hub de SignalR o un registro propio de conexiones activas por GameInstanceId)
    }
}