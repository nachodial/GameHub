namespace GameHub.Api.Games;

using GameHub.Api.Filters;
using GameHub.Application.Games.DTOs;
using GameHub.Application.Games.Services;
using GameHub.Domain.Enums;

public static class GameEndpoints
{
    public static void MapGameEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/games")
            .WithTags("Games")
            .RequireAuthorization(UserRole.Admin.ToString());

        group.MapGet("/", async (GameService service) => await service.Index());
        group.MapGet("/{gameId:int}", async (int gameId, GameService service) => await service.Show(gameId));
        group.MapPost("/", async (CreateGameRequest request, GameService service) => await service.Create(request))
            .AddEndpointFilter<ValidationFilter<CreateGameRequest>>();
        group.MapPut("/{gameId:int}", async (int gameId, ReplaceGameRequest request, GameService service) => await service.Replace(gameId, request))
            .AddEndpointFilter<ValidationFilter<ReplaceGameRequest>>();
        group.MapPatch("/{gameId:int}", async (int gameId, UpdateGameRequest request, GameService service) => await service.Update(gameId, request))
            .AddEndpointFilter<ValidationFilter<UpdateGameRequest>>();
        group.MapDelete("/{gameId:int}", async (int gameId, GameService service) => await service.Delete(gameId));
    }
}
