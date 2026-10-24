namespace GameHub.Presentation.Api.Matches;

using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using GameHub.Presentation.Filters;
using GameHub.Application.Common.Models;
using GameHub.Application.Matches.DTOs;
using GameHub.Application.Matches.Queries;
using GameHub.Application.Matches.Services;
using GameHub.Domain.Enums;

public static class MatchEndpoints
{
    public static void MapMatchEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/matches")
            .WithTags("Matches")
            .RequireAuthorization(UserRole.Guest.ToString());

        group.MapGet("/", async ([AsParameters] PageRequest page, [AsParameters] MatchFilter filter,
                ClaimsPrincipal principal, MatchService service, CancellationToken ct)
            => await service.Index(page, filter, principal, ct))
            .AddEndpointFilter<ValidationFilter<PageRequest>>();
        group.MapGet("/{matchId:int}", async (int matchId, ClaimsPrincipal principal, MatchService service) => await service.Show(matchId, principal));
        group.MapPost("/custom", async (CreateCustomMatchRequest request, ClaimsPrincipal principal, MatchService service) => await service.CreateCustom(request, principal))
            .AddEndpointFilter<ValidationFilter<CreateCustomMatchRequest>>();
        group.MapPost("/{matchId:int}/join", async (int matchId, JoinMatchRequest request, ClaimsPrincipal principal, MatchParticipationService service) => await service.Join(matchId, request, principal))
            .AddEndpointFilter<ValidationFilter<JoinMatchRequest>>();
        group.MapPost("/join-by-code/{joinCode}", async (string joinCode, JoinMatchRequest request, ClaimsPrincipal principal, MatchParticipationService service) => await service.JoinByCode(joinCode, request, principal))
            .AddEndpointFilter<ValidationFilter<JoinMatchRequest>>();
        group.MapDelete("/{matchId:int}/leave", async (int matchId, ClaimsPrincipal principal, MatchParticipationService service) => await service.Leave(matchId, principal));
        group.MapPost("/", async (CreateMatchRequest request, MatchService service) => await service.Create(request))
            .AddEndpointFilter<ValidationFilter<CreateMatchRequest>>()
            .RequireAuthorization(UserRole.Admin.ToString());
        group.MapPut("/{matchId:int}", async (int matchId, ReplaceMatchRequest request, MatchService service) => await service.Replace(matchId, request))
            .AddEndpointFilter<ValidationFilter<ReplaceMatchRequest>>()
            .RequireAuthorization(UserRole.Admin.ToString());
        group.MapPatch("/{matchId:int}", async (int matchId, UpdateMatchRequest request, MatchService service) => await service.Update(matchId, request))
            .AddEndpointFilter<ValidationFilter<UpdateMatchRequest>>()
            .RequireAuthorization(UserRole.Admin.ToString());
        group.MapDelete("/{matchId:int}", async (int matchId, MatchService service) => await service.Delete(matchId))
            .RequireAuthorization(UserRole.Admin.ToString());
    }
}
