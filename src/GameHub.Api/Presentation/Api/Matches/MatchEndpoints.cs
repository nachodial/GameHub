namespace GameHub.Presentation.Api.Matches;

using System.Security.Claims;
using GameHub.Application.Common.Models;
using GameHub.Application.Matches.DTOs;
using GameHub.Application.Matches.Queries;
using GameHub.Application.Matches.Services;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Extensions;
using GameHub.Presentation.Filters;

public static class MatchEndpoints
{
    public static void MapMatchEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/matches")
            .WithTags("Matches")
            .RequireAuthorization(UserRole.Guest.ToString());

        group.MapGet("/", async ([AsParameters] PageRequest page, [AsParameters] MatchFilter filter,
            ClaimsPrincipal principal, MatchService service, CancellationToken cancellationToken) =>
        {
            var (matches, error) = await service.ListMatchesAsync(page, filter, principal.GetUserId(), cancellationToken);
            return error is null ? Results.Ok(matches) : Results.BadRequest(new { error });
        }).AddEndpointFilter<ValidationFilter<PageRequest>>();

        group.MapGet("/{matchId:int}", async (int matchId, ClaimsPrincipal principal,
            MatchService service, CancellationToken cancellationToken)
            => ToHttpResult(await service.GetMatchAsync(matchId, principal.GetUserId(), cancellationToken)));

        group.MapGet("/{matchId:int}/reconnect-status", async (int matchId, ClaimsPrincipal principal,
            HttpResponse response, MatchService service, CancellationToken cancellationToken) =>
        {
            response.Headers.CacheControl = "no-store";
            var status = await service.GetReconnectStatusAsync(matchId, principal.GetUserId(), cancellationToken);
            return status is null ? Results.NotFound() : Results.Ok(status);
        });

        group.MapPost("/custom", async (CreateCustomMatchRequest request, ClaimsPrincipal principal,
            MatchService service, CancellationToken cancellationToken)
            => ToHttpResult(await service.CreateCustomMatchAsync(request, principal.GetUserId(), cancellationToken), created: true))
            .AddEndpointFilter<ValidationFilter<CreateCustomMatchRequest>>();

        group.MapPost("/{matchId:int}/join", async (int matchId, JoinMatchRequest request, ClaimsPrincipal principal,
            MatchParticipationService service, CancellationToken cancellationToken)
            => ToHttpResult(await service.JoinByIdAsync(matchId, request, principal.GetUserId(), cancellationToken)))
            .AddEndpointFilter<ValidationFilter<JoinMatchRequest>>();

        group.MapGet("/invitations/{joinCode}", async (string joinCode, ClaimsPrincipal principal,
            HttpResponse response, MatchService service, CancellationToken cancellationToken) =>
        {
            response.Headers.CacheControl = "no-store";
            return ToHttpResult(await service.PreviewInvitationAsync(joinCode, principal.GetUserId(), cancellationToken));
        });

        group.MapPost("/join-by-code/{joinCode}", async (string joinCode, JoinMatchRequest request, ClaimsPrincipal principal,
            MatchParticipationService service, CancellationToken cancellationToken)
            => ToHttpResult(await service.JoinByCodeAsync(joinCode, request, principal.GetUserId(), cancellationToken)))
            .AddEndpointFilter<ValidationFilter<JoinMatchRequest>>();

        group.MapDelete("/{matchId:int}/leave", async (int matchId, ClaimsPrincipal principal,
            MatchParticipationService service, CancellationToken cancellationToken)
            => ToHttpResult(await service.LeaveMatchAsync(matchId, principal.GetUserId(), cancellationToken)));

        group.MapPost("/{matchId:int}/start", async (int matchId, ClaimsPrincipal principal,
            MatchLifecycleService service, CancellationToken cancellationToken)
            => ToHttpResult(await service.StartMatchAsync(matchId, principal.GetUserId(), cancellationToken)));

        group.MapPost("/{matchId:int}/cancel", async (int matchId, ClaimsPrincipal principal,
            MatchLifecycleService service, CancellationToken cancellationToken)
            => ToHttpResult(await service.CancelMatchAsync(matchId, principal.GetUserId(), principal.IsAdmin(), cancellationToken)));
    }

    private static IResult ToHttpResult(MatchOperationResult result, bool created = false)
    {
        if (result.Response is { } match)
            return created ? Results.Created($"/api/matches/{match.Id}", match) : Results.Ok(match);

        var problem = new { code = result.Error.ToString() };
        return result.Error switch
        {
            MatchError.MatchNotFound => Results.NotFound(problem),
            MatchError.UserNotFound => Results.Unauthorized(),
            MatchError.AccessDenied or MatchError.InvalidPassword => Results.Json(problem, statusCode: 403),
            MatchError.InvalidState or MatchError.SeatUnavailable or MatchError.NotEnoughPlayers => Results.Conflict(problem),
            _ => Results.BadRequest(problem)
        };
    }
}
