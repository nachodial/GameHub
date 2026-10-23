using System.Security.Claims;
using GameHub.Application.Users.Services;
using GameHub.Application.Users.Validators;
using GameHub.Presentation.Filters;
using Microsoft.AspNetCore.Mvc;

namespace GameHub.Presentation.Api.Users;

public static class UserEndpoints
{
    public static void MapUserEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/users").WithTags("Users").RequireAuthorization();

        group.MapPost("/avatar", async (
                IFormFile avatar,
                ClaimsPrincipal principal,
                [FromServices] UserService userService,
                CancellationToken ct) =>
                await userService.UpdateAvatarAsync(principal, avatar, ct))
            .DisableAntiforgery() // Deshabilitado por usar jwt
            .WithMetadata(new RequestSizeLimitAttribute(4 * 1024 * 1024));

        group.MapPatch("/{userId:int}", async (
                int userId,
                UpdateUserRequest request,
                ClaimsPrincipal principal,
                UserService service,
                CancellationToken ct) =>
                await service.Update(userId, request, principal, ct))
            .AddEndpointFilter<ValidationFilter<UpdateUserRequest>>();
    }
}
