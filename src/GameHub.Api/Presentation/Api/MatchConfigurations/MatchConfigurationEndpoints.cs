namespace GameHub.Presentation.Api.MatchConfigurations;

using System.Threading;
using Microsoft.AspNetCore.Mvc;
using GameHub.Presentation.Filters;
using GameHub.Application.Common.Models;
using GameHub.Application.MatchConfigurations.DTOs;
using GameHub.Application.MatchConfigurations.Queries;
using GameHub.Application.MatchConfigurations.Services;
using GameHub.Domain.Enums;

public static class MatchConfigurationEndpoints
{
    public static void MapMatchConfigurationEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/match-configurations")
            .WithTags("MatchConfigurations")
            .RequireAuthorization(UserRole.Admin.ToString());

        group.MapGet("/", async ([AsParameters] PageRequest page, [AsParameters] MatchConfigurationFilter filter,
                MatchConfigurationService service, CancellationToken ct)
            => await service.Index(page, filter, ct))
            .AddEndpointFilter<ValidationFilter<PageRequest>>();
        group.MapGet("/{id:int}", async (int id, MatchConfigurationService service) => await service.Show(id));
        group.MapPost("/", async (CreateMatchConfigurationRequest request, MatchConfigurationService service) => await service.Create(request))
            .AddEndpointFilter<ValidationFilter<CreateMatchConfigurationRequest>>();
        group.MapPut("/{id:int}", async (int id, ReplaceMatchConfigurationRequest request, MatchConfigurationService service) => await service.Replace(id, request))
            .AddEndpointFilter<ValidationFilter<ReplaceMatchConfigurationRequest>>();
        group.MapPatch("/{id:int}", async (int id, UpdateMatchConfigurationRequest request, MatchConfigurationService service) => await service.Update(id, request))
            .AddEndpointFilter<ValidationFilter<UpdateMatchConfigurationRequest>>();
        group.MapDelete("/{id:int}", async (int id, MatchConfigurationService service) => await service.Delete(id));
    }
}
