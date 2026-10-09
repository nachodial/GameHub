// Infrastructure/Extensions/GameConnectionExtensions.cs
namespace GameHub.Infrastructure.Extensions;

using GameHub.Application.Common.Interfaces;
using GameHub.Domain.Constants;
using GameHub.Infrastructure.GameConnection;
using GameHub.Infrastructure.RealTime;

public static class GameConnectionExtensions
{
    public static IServiceCollection AddGameConnectionHandlers(this IServiceCollection services)
    {
        services.AddKeyedScoped<IGameActionHandler, ConnectFourActionHandler>(GameModuleKeys.ConnectFour);

        services.AddScoped<ForwardingActionHandler>();
        services.AddScoped<GameActionDispatcher>();

        return services;
    }
}