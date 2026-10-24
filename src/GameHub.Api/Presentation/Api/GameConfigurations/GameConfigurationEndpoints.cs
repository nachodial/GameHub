namespace GameHub.Presentation.Api.GameConfigurations;

using System.Threading;
using Microsoft.AspNetCore.Mvc;
using GameHub.Presentation.Filters;
using GameHub.Application.Common.Models;
using GameHub.Application.GameConfigurations.DTOs;
using GameHub.Application.GameConfigurations.Queries;
using GameHub.Application.GameConfigurations.Services;
using GameHub.Domain.Enums;

public static class GameConfigurationEndpoints
{
    public static void MapGameConfigurationEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/game-configurations")
            .WithTags("GameConfigurations")
            .RequireAuthorization(UserRole.Admin.ToString());

        group.MapGet("/", async ([AsParameters] PageRequest page, [AsParameters] GameConfigurationFilter filter,
                GameConfigurationService service, CancellationToken ct)
            => await service.Index(page, filter, ct))
            .AddEndpointFilter<ValidationFilter<PageRequest>>();
        group.MapGet("/{id:int}", async (int id, GameConfigurationService service) => await service.Show(id));
        group.MapPost("/", async (CreateGameConfigurationRequest request, GameConfigurationService service) => await service.Create(request))
            .AddEndpointFilter<ValidationFilter<CreateGameConfigurationRequest>>();
        group.MapPut("/{id:int}", async (int id, ReplaceGameConfigurationRequest request, GameConfigurationService service) => await service.Replace(id, request))
            .AddEndpointFilter<ValidationFilter<ReplaceGameConfigurationRequest>>();
        group.MapPatch("/{id:int}", async (int id, UpdateGameConfigurationRequest request, GameConfigurationService service) => await service.Update(id, request))
            .AddEndpointFilter<ValidationFilter<UpdateGameConfigurationRequest>>();
        group.MapDelete("/{id:int}", async (int id, GameConfigurationService service) => await service.Delete(id));
    }
}
