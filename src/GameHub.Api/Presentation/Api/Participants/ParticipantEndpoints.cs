namespace GameHub.Presentation.Api.Participants;

using GameHub.Presentation.Filters;
using GameHub.Application.Participants.DTOs;
using GameHub.Application.Participants.Services;
using GameHub.Domain.Enums;

public static class ParticipantEndpoints
{
    public static void MapParticipantEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/participants")
            .WithTags("Participants")
            .RequireAuthorization(UserRole.Admin.ToString());

        group.MapGet("/", async (ParticipantService service) => await service.Index());
        group.MapGet("/{id:int}", async (int id, ParticipantService service) => await service.Show(id));
        group.MapPost("/", async (CreateParticipantRequest request, ParticipantService service) => await service.Create(request))
            .AddEndpointFilter<ValidationFilter<CreateParticipantRequest>>();
        group.MapPut("/{id:int}", async (int id, ReplaceParticipantRequest request, ParticipantService service) => await service.Replace(id, request))
            .AddEndpointFilter<ValidationFilter<ReplaceParticipantRequest>>();
        group.MapPatch("/{id:int}", async (int id, UpdateParticipantRequest request, ParticipantService service) => await service.Update(id, request))
            .AddEndpointFilter<ValidationFilter<UpdateParticipantRequest>>();
        group.MapDelete("/{id:int}", async (int id, ParticipantService service) => await service.Delete(id));
    }
}
