namespace GameHub.Api.Matches;

using GameHub.Api.Filters;
using GameHub.Application.Matches.DTOs;
using GameHub.Application.Matches.Services;
using GameHub.Domain.Enums;

public static class MatchEndpoints
{
    public static void MapMatchEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/matches")
            .WithTags("Matches")
            .RequireAuthorization(UserRole.Admin.ToString());

        group.MapGet("/", async (MatchService service) => await service.Index());
        group.MapGet("/{matchId:int}", async (int matchId, MatchService service) => await service.Show(matchId));
        group.MapPost("/", async (CreateMatchRequest request, MatchService service) => await service.Create(request))
            .AddEndpointFilter<ValidationFilter<CreateMatchRequest>>();
        group.MapPut("/{matchId:int}", async (int matchId, ReplaceMatchRequest request, MatchService service) => await service.Replace(matchId, request))
            .AddEndpointFilter<ValidationFilter<ReplaceMatchRequest>>();
        group.MapPatch("/{matchId:int}", async (int matchId, UpdateMatchRequest request, MatchService service) => await service.Update(matchId, request))
            .AddEndpointFilter<ValidationFilter<UpdateMatchRequest>>();
        group.MapDelete("/{matchId:int}", async (int matchId, MatchService service) => await service.Delete(matchId));
    }
}
