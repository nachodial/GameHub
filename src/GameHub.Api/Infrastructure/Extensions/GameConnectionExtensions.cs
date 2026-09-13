// Infrastructure/Extensions/GameConnectionExtensions.cs
namespace GameHub.Infrastructure.Extensions;

using GameHub.Application.Common.Interfaces;
using GameHub.Infrastructure.GameConnection;

public static class GameConnectionExtensions
{
    public static IServiceCollection AddGameConnectionHandlers(this IServiceCollection services)
    {
        services.AddKeyedScoped<IGameConnectionHandler, ConnectFourConnectionHandler>(ConnectFourConnectionHandler.GameModuleKey);

        services.AddScoped<ForwardingConnectionHandler>();
        services.AddScoped<GameConnectionDispatcher>();

        return services;
    }
}