namespace GameHub.Infrastructure.Extensions;

using GameHub.Application.GameEngines;
using GameHub.Application.GameEngines.ConnectFour;
using GameHub.Application.GameEngines.ConnectFour.DTOs;
using GameHub.Application.Matches.Services;
using GameHub.Domain.Constants;
using GameHub.Infrastructure.GameConnection;
using GameHub.Infrastructure.RealTime;

public static class GameConnectionExtensions
{
    public static IServiceCollection AddGameConnectionHandlers(this IServiceCollection services)
    {
        // Juegos internos: keyed por GameModule. Un "<gameModule>" nuevo se agrega acá.
        services.AddKeyedScoped<IInternalGame, ConnectFourGame>(GameModuleKeys.ConnectFour);

        // Broadcaster y pipeline comparten el AppDbContext scoped de la invocación.
        services.AddScoped<IMatchBroadcaster, MatchBroadcaster>();
        services.AddScoped<GameActionPipeline>();

        // Forwarder de juegos externos: contrato sin cambios (no implementado todavía).
        services.AddScoped<ForwardingActionHandler>();
        services.AddScoped<GameActionDispatcher>();

        return services;
    }
}
