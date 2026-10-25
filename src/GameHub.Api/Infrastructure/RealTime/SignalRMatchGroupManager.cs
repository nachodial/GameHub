using System;
using System.Globalization;
using GameHub.Application.Common.Interfaces;
using GameHub.Presentation.RealTime;
using Microsoft.AspNetCore.SignalR;

namespace GameHub.Infrastructure.RealTime;

public sealed class SignalRMatchGroupManager(
    IHubContext<RealtimeHub> hubContext,
    UserConnectionRegistry registry,
    ILogger<SignalRMatchGroupManager> logger) : IMatchGroupManager
{
    public async Task RemoveUserFromMatchAsync(int userId, int matchId)
    {
        try
        {
            var group = RealtimeGroups.Match(matchId);
            foreach (var cid in registry.GetConnectionIds(userId.ToString(CultureInfo.InvariantCulture)))
                await hubContext.Groups.RemoveFromGroupAsync(cid, group);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "No se pudo quitar al usuario {UserId} del grupo de la partida {MatchId}.", userId, matchId);
        }
    }
}