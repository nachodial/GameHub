namespace GameHub.Presentation.Api.Configurations;

using System.Threading;
using Microsoft.AspNetCore.Mvc;
using GameHub.Presentation.Filters;
using GameHub.Domain.Enums;
using GameHub.Application.Common.Models;
using GameHub.Application.Configuration.DTOs;
using GameHub.Application.Configuration.Queries;
using GameHub.Application.Configuration.Services;

public static class ConfigurationEndpoints
{
    public static void MapConfigurationEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/configurations")
            .WithTags("Configurations")
            .RequireAuthorization(UserRole.Admin.ToString());

        group.MapGet("/", async ([AsParameters] PageRequest page, [AsParameters] ConfigurationFilter filter,
                ConfigurationService service, CancellationToken ct)
            => await service.Index(page, filter, ct))
            .AddEndpointFilter<ValidationFilter<PageRequest>>();

        group.MapGet("/{configId:int}", async (int configId, ConfigurationService service) => await service.Show(configId));

        group.MapPost("/", async (CreateConfigurationRequest request, ConfigurationService service) => await service.Create(request))
            .AddEndpointFilter<ValidationFilter<CreateConfigurationRequest>>();

        group.MapPut("/{configId:int}", async (int configId, ReplaceConfigurationRequest request, ConfigurationService service) => await service.Replace(configId, request))
            .AddEndpointFilter<ValidationFilter<ReplaceConfigurationRequest>>();

        group.MapPatch("/{configId:int}", async (int configId, UpdateConfigurationRequest request, ConfigurationService service) => await service.Update(configId, request))
            .AddEndpointFilter<ValidationFilter<UpdateConfigurationRequest>>();

        group.MapDelete("/{configId:int}", async (int configId, ConfigurationService service) => await service.Delete(configId));
    }
}
