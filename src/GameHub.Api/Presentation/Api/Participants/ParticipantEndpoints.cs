namespace GameHub.Presentation.Api.Participants;

using System.Threading;
using GameHub.Presentation.Filters;
using GameHub.Application.Common.Models;
using GameHub.Application.Participants.Queries;
using GameHub.Application.Participants.Services;
using GameHub.Domain.Enums;

public static class ParticipantEndpoints
{
    public static void MapParticipantEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/participants")
            .WithTags("Participants")
            .RequireAuthorization(UserRole.Admin.ToString());

        group.MapGet("/", async ([AsParameters] PageRequest page, [AsParameters] ParticipantFilter filter,
            ParticipantService service, CancellationToken cancellationToken) =>
        {
            var (items, error) = await service.ListParticipantsAsync(page, filter, cancellationToken);
            return error is null ? Results.Ok(items) : Results.BadRequest(new { error });
        }).AddEndpointFilter<ValidationFilter<PageRequest>>();

        group.MapGet("/{id:int}", async (int id, ParticipantService service, CancellationToken cancellationToken) =>
        {
            var details = await service.GetParticipantAsync(id, cancellationToken);
            return details is null ? Results.NotFound() : Results.Ok(details);
        });
    }
}
