using System.Globalization;
using GameHub.Application.Common.Interfaces;
using GameHub.Presentation.RealTime;
using Microsoft.AspNetCore.SignalR;

namespace GameHub.Infrastructure.RealTime;

public sealed class SignalRMatchGroupManager(
    IHubContext<RealtimeHub> hubContext,
    IHubContext<MatchHub> gameHub,
    UserConnectionRegistry registry,
    ILogger<SignalRMatchGroupManager> logger) : IMatchGroupManager
{
    public async Task RemoveUserFromMatchAsync(int userId, int matchId)
    {
        var group = RealtimeGroups.Match(matchId);
        foreach (var connectionId in registry.GetConnectionIds(userId.ToString(CultureInfo.InvariantCulture)))
        {
            try
            {
                await Task.WhenAll(
                    hubContext.Groups.RemoveFromGroupAsync(connectionId, group),
                    gameHub.Groups.RemoveFromGroupAsync(connectionId, group));
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "No se pudo quitar la conexión {ConnectionId} de la partida {MatchId}.", connectionId, matchId);
            }
        }
    }
}
