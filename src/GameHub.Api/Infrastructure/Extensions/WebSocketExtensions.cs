namespace GameHub.Infrastructure.Extensions;

using GameHub.Application.Common.Interfaces;
using GameHub.Infrastructure.RealTime;
using Microsoft.AspNetCore.SignalR;

public static class WebSocketExtensions
{
    public static IServiceCollection SetupWebSocket(this IServiceCollection services)
    {

        services.AddSignalR(options =>
        {
            options.EnableDetailedErrors = true;
        });

        services.AddSingleton<IUserIdProvider, GameHubUserIdProvider>();
        services.AddSingleton<IRealtimeNotifier, SignalRRealtimeNotifier>();
        services.AddSingleton<IMatchGroupManager, SignalRMatchGroupManager>();
        services.AddSingleton<UserConnectionRegistry>();
        services.AddSingleton<ConnectedUsersPresence>();

        return services;
    }
}