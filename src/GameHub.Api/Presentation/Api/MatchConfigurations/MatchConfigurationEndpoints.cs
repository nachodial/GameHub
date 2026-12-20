namespace GameHub.Presentation.Api.MatchConfigurations;

using System.Threading;
using GameHub.Presentation.Filters;
using GameHub.Application.Common.Models;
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
            MatchConfigurationService service, CancellationToken cancellationToken) =>
        {
            var (items, error) = await service.ListMatchConfigurationsAsync(page, filter, cancellationToken);
            return error is null ? Results.Ok(items) : Results.BadRequest(new { error });
        }).AddEndpointFilter<ValidationFilter<PageRequest>>();

        group.MapGet("/{id:int}", async (int id, MatchConfigurationService service, CancellationToken cancellationToken) =>
        {
            var details = await service.GetMatchConfigurationAsync(id, cancellationToken);
            return details is null ? Results.NotFound() : Results.Ok(details);
        });
    }
}
