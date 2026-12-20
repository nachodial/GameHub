namespace GameHub.Presentation.Api.Auth;

using System.Security.Claims;
using GameHub.Domain.Enums;
using GameHub.Presentation.Filters;
using GameHub.Application.Auth.DTOs;
using GameHub.Application.Auth.Services;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/anonymous", async (HttpContext httpContext, AuthService service) => await service.RegisterGuest(httpContext));
        group.MapPost("/register", Register).AddEndpointFilter<ValidationFilter<RegisterRequest>>().RequireAuthorization();
        group.MapPost("/login", async (LoginRequest request, HttpContext httpContext, AuthService service) => await service.LoginAsync(httpContext, request)).AddEndpointFilter<ValidationFilter<LoginRequest>>();
        group.MapPost("/logout", async (HttpContext httpContext, AuthService service) => await service.LogoutAsync(httpContext));
        group.MapGet("/me", async (ClaimsPrincipal principal, AuthService service) => await service.GetMeAsync(principal)).RequireAuthorization();

        group.MapPost("/refresh", async (HttpContext httpContext, AuthService service) => await service.RefreshAccessTokenAsync(httpContext));

        // Endpoint de ejemplo protegido — solo Admin
        group.MapGet("/admin-only", () => Results.Ok("solo admins"))
             .RequireAuthorization(UserRole.Admin.ToString());
    }

    // ejemplo de como ir separando endpoints del handler sin necesidad de crear un nuevo archivo aun
    private static Task<IResult> Register(
        ClaimsPrincipal principal,
        RegisterRequest req,
        AuthService service)
    {
        return service.RegisterAsync(principal, req);
    }

    // Después si crece se puede mover a un archivo handler tipo AuthHandlers.cs en la misma carpeta que los endpoints
    // O separar en varios handlers si es demasiada lógica

    // Api/Auth/AuthEndpoints.cs
    //     group.MapPost("/register", AuthHandlers.Register);

    // Api/Auth/AuthHandlers.cs
    //     public static class AuthHandlers
    //     {
    //         public static Task<IResult> Register(
    //             RegisterRequest request,
    //             AuthService service)
    //                 => service.RegisterAsync(request);
    //     }
}
