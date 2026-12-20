namespace GameHub.Infrastructure.Extensions;

using GameHub.Application.GameEngines;
using GameHub.Application.GameEngines.ConnectFour;
using GameHub.Application.Matches.Services;
using GameHub.Domain.Constants;
using GameHub.Infrastructure.RealTime;

public static class GameConnectionExtensions
{
    public static IServiceCollection AddGameConnectionHandlers(this IServiceCollection services)
    {
        services.AddKeyedScoped<IInternalGame, ConnectFourGame>(new GameEngineKey(GameModuleKeys.ConnectFour, 1));

        // Broadcaster y pipeline comparten el AppDbContext scoped de la invocación.
        services.AddScoped<IMatchBroadcaster, MatchBroadcaster>();
        services.AddScoped<GameActionPipeline>();

        return services;
    }
}
