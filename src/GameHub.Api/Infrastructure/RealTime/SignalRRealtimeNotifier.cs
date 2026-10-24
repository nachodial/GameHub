
namespace GameHub.Infrastructure.RealTime;

using System.Globalization;
using GameHub.Application.Common.Interfaces;
using GameHub.Presentation.RealTime;
using Microsoft.AspNetCore.SignalR;

public sealed class SignalRRealtimeNotifier(
    IHubContext<RealtimeHub> hubContext,
    ILogger<SignalRRealtimeNotifier> logger) : IRealtimeNotifier
{
    private readonly IHubContext<RealtimeHub> _hubContext = hubContext;
    private readonly ILogger<SignalRRealtimeNotifier> _logger = logger;

    public Task SendToUserAsync(
        int userId,
        string eventName,
        object payload,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(eventName);
        ArgumentNullException.ThrowIfNull(payload);

        return _hubContext.Clients
            .User(userId.ToString(CultureInfo.InvariantCulture))
            .SendAsync(eventName, payload, cancellationToken);
    }

    public async Task SendToMatchAsync(
        int matchId,
        string eventName,
        object payload,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(matchId);
        ArgumentException.ThrowIfNullOrWhiteSpace(eventName);
        ArgumentNullException.ThrowIfNull(payload);

        try
        {
            await _hubContext.Clients
                .Group(RealtimeGroups.Match(matchId))
                .SendAsync(eventName, payload, cancellationToken);
        }
        catch (Exception ex)
        {
            // La partida ya se persistió; una falla de notificación no debe romper la operación.
            _logger.LogWarning(ex, "No se pudo notificar el evento {EventName} de la partida {MatchId}.", eventName, matchId);
        }
    }
}
