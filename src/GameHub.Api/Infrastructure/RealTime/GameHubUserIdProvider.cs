
namespace GameHub.Infrastructure.RealTime;

using System.Globalization;
using Microsoft.AspNetCore.SignalR;

public sealed class GameHubUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection)
    {
        var userId = connection.User;

        if (userId?.Identity?.IsAuthenticated != true)
            return null;

        var sub = userId.FindFirst("sub")?.Value;

        return int.TryParse(sub, out var id) && id > 0
            ? id.ToString(CultureInfo.InvariantCulture)
            : null;
    }
}
