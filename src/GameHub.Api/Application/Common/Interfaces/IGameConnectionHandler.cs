using System.Net.WebSockets;

public interface IGameConnectionHandler
{
    string GameModule { get; } // debe matchear Game.GameModule
    Task HandleConnectionAsync(Match match, WebSocket socket, User user, CancellationToken ct);
}