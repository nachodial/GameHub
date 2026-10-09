using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using GameHub.Domain.Enums;

namespace GameHub.Infrastructure.Extensions;

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// Obtiene el id del User autenticado
    /// </summary>
    /// <param name="principal"></param>
    /// <returns></returns>
    public static int GetUserId(this ClaimsPrincipal principal)
        => int.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);

    /// <summary>
    /// Retorna `True` si el User tiene el rol `Admin`
    /// </summary>
    /// <param name="principal"></param>
    /// <returns></returns>
    public static bool IsAdmin(this ClaimsPrincipal principal) => principal.IsInRole(UserRole.Admin.ToString());
}