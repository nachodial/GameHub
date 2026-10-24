namespace GameHub.Presentation.Api.Games;

using System.Security.Claims;
using GameHub.Presentation.Filters;
using GameHub.Application.Common.Models;
using GameHub.Application.Games.DTOs;
using GameHub.Application.Games.Queries;
using GameHub.Application.Games.Services;
using GameHub.Domain.Enums;

public static class GameEndpoints
{
    public static void MapGameEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/games")
            .WithTags("Games")
            .RequireAuthorization(UserRole.Guest.ToString());

        group.MapGet("/", async ([AsParameters] PageRequest page, [AsParameters] GameFilter filter,
                ClaimsPrincipal principal, GameService service, CancellationToken ct)
            => await service.Index(page, filter, principal, ct))
            .AddEndpointFilter<ValidationFilter<PageRequest>>();
        group.MapGet("/{gameId:int}", async (int gameId, ClaimsPrincipal principal, GameService service) => await service.Show(gameId, principal));
        group.MapPost("/", async (CreateGameRequest request, GameService service) => await service.Create(request))
            .AddEndpointFilter<ValidationFilter<CreateGameRequest>>()
            .RequireAuthorization(UserRole.Admin.ToString());
        group.MapPut("/{gameId:int}", async (int gameId, ReplaceGameRequest request, GameService service) => await service.Replace(gameId, request))
            .AddEndpointFilter<ValidationFilter<ReplaceGameRequest>>()
            .RequireAuthorization(UserRole.Admin.ToString());
        group.MapPatch("/{gameId:int}", async (int gameId, UpdateGameRequest request, GameService service) => await service.Update(gameId, request))
            .AddEndpointFilter<ValidationFilter<UpdateGameRequest>>()
            .RequireAuthorization(UserRole.Admin.ToString());
        group.MapDelete("/{gameId:int}", async (int gameId, GameService service) => await service.Delete(gameId))
            .RequireAuthorization(UserRole.Admin.ToString());
    }
}
