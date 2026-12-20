namespace GameHub.Application.GameEngines;

using GameHub.Domain.Entities;

public readonly record struct GameEngineKey(string Module, int EngineVersion);

public static class GameEngineResolution
{
    public static IInternalGame? GetGameEngine(this IServiceProvider services, Game game)
        => services.GetKeyedService<IInternalGame>(new GameEngineKey(game.GameModule, game.EngineVersion));

    public static IInternalGame? GetGameEngine(this IServiceProvider services, Match match)
        => services.GetKeyedService<IInternalGame>(new GameEngineKey(match.GameModule, match.EngineVersion));
}
