using GameHub.Infrastructure.RealTime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace GameHub.Presentation.RealTime;

/// <summary>
/// Notificaciones generales, matchmaking y eventos personales
/// </summary>
[Authorize]
public class RealtimeHub(ConnectedUsersPresence presence) : Hub
{
    private readonly ConnectedUsersPresence _presence = presence;

    public override async Task OnConnectedAsync()
    {
        var userId = Context.UserIdentifier;

        if (string.IsNullOrWhiteSpace(userId))
        {
            Context.Abort();
            return;
        }

        await _presence.UserConnectedAsync(
            userId,
            Context.ConnectionId,
            Context.ConnectionAborted);

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = Context.UserIdentifier;

        if (!string.IsNullOrWhiteSpace(userId))
        {
            // No usamos ConnectionAborted aquí: al desconectarse,
            // ese token ya puede estar cancelado y bloquear el broadcast.
            await _presence.UserDisconnectedAsync(
                userId,
                Context.ConnectionId);
        }

        await base.OnDisconnectedAsync(exception);
    }
}
