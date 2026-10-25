using GameHub.Infrastructure.Data;
using GameHub.Infrastructure.Extensions;
using GameHub.Infrastructure.RealTime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace GameHub.Presentation.RealTime;

/// <summary>
/// Notificaciones generales, matchmaking y eventos personales
/// </summary>
[Authorize]
public class RealtimeHub(
    ConnectedUsersPresence presence,
    UserConnectionRegistry registry,
    AppDbContext context
) : Hub
{
    private readonly ConnectedUsersPresence _presence = presence;
    private readonly UserConnectionRegistry _registry = registry;
    private readonly AppDbContext _context = context;

    /// <summary>
    /// Suscribe la conexión a los cambios de una partida en la que el usuario participa.
    /// </summary>
    public async Task JoinMatchGroup(int matchId)
    {
        var userId = Context.User?.GetUserId();
        if (userId == null || userId <= 0)
        {
            Context.Abort();
            return;
        }

        var isParticipant = await _context.Participants
            .AnyAsync(p => p.MatchId == matchId && p.UserId == userId, Context.ConnectionAborted);

        if (!isParticipant)
        {
            Context.Abort();
            return;
        }

        await Groups.AddToGroupAsync(
            Context.ConnectionId,
            RealtimeGroups.Match(matchId),
            Context.ConnectionAborted);
    }

    public Task LeaveMatchGroup(int matchId)
        => Groups.RemoveFromGroupAsync(
            Context.ConnectionId,
            RealtimeGroups.Match(matchId),
            Context.ConnectionAborted);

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

        _registry.Add(userId, Context.ConnectionId);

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

            _registry.Remove(userId, Context.ConnectionId);
        }

        await base.OnDisconnectedAsync(exception);
    }
}
