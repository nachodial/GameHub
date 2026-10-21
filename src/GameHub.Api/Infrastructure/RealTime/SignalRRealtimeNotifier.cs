
namespace GameHub.Infrastructure.RealTime;

using System.Globalization;
using GameHub.Application.Common.Interfaces;
using GameHub.Presentation.RealTime;
using Microsoft.AspNetCore.SignalR;

public sealed class SignalRRealtimeNotifier(IHubContext<RealtimeHub> hubContext) : IRealtimeNotifier
{
    private readonly IHubContext<RealtimeHub> _hubContext = hubContext;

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
}
