namespace GameHub.Infrastructure.Extensions;

using GameHub.Application.Common.Interfaces;
using GameHub.Application.Realtime;
using GameHub.Infrastructure.RealTime;
using Microsoft.AspNetCore.SignalR;

public static class WebSocketExtensions
{
    public static IServiceCollection SetupWebSocket(this IServiceCollection services, IConfiguration? configuration = null)
    {
        services.AddSignalR();
        var options = services.AddOptions<DisconnectOptions>();
        if (configuration is not null)
            options.Bind(configuration.GetSection("Disconnect"));
        options.Validate(value => value.Pending > TimeSpan.Zero && value.Started > TimeSpan.Zero,
            "Los plazos de desconexión deben ser positivos.")
            .Validate(value => value.CheckInterval.TotalMilliseconds is >= 1 and <= 4294967294,
                "Disconnect:CheckInterval debe ser un intervalo válido para PeriodicTimer.")
            .ValidateOnStart();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<MatchPresence>();
        services.AddHostedService<MatchDisconnectWorker>();

        services.AddSingleton<IUserIdProvider, GameHubUserIdProvider>();
        services.AddSingleton<IRealtimeNotifier, SignalRRealtimeNotifier>();
        services.AddSingleton<IMatchGroupManager, SignalRMatchGroupManager>();
        services.AddSingleton<UserConnectionRegistry>();
        services.AddSingleton<ConnectedUsersPresence>();

        return services;
    }
}