namespace GameHub.Application.Auth.Services;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Configuration;
using GameHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

public class TokenService(
    IOptions<JwtOptions> jwtOptions,
    AppDbContext context
    )
{
    private readonly JwtOptions _jwtOptions = jwtOptions.Value;
    private readonly AppDbContext _context = context;

    public string GenerateAccessToken(
        User user,
        IReadOnlyList<UserRole> roles)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtOptions.Key));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        // Un claim por cada rol -> permite RequireRole() y [Authorize(Roles="Admin")]
        List<Claim> claims = [
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Nickname, user.Nickname),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim("isGuest", (roles.Count == 1 && roles[0] == UserRole.Guest).ToString().ToLowerInvariant()),
            ..roles.Select(r => new Claim("role", r.ToString()))
        ];

        // claims.AddRange(roles.Select(r => new Claim("role", r)));

        var token = new JwtSecurityToken(
            issuer: _jwtOptions.Issuer,
            audience: _jwtOptions.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_jwtOptions.ExpiresInMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public (string token, string hash) GenerateRefreshToken()
    {
        var raw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));

        return (raw, hash);
    }

    /// <summary>
    /// Consume el refresh token
    /// 
    /// <para>
    /// IMPORTANTE: el token se actualiza pero no se actualiza la BD, es responsabilidad del caller ejecutar _context.SaveChangesAsync()
    /// </para>
    /// </summary>
    /// <param name="raw"></param>
    /// <returns></returns>
    public async Task<RefreshToken?> ConsumeRefreshToken(string raw)
    {
        var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
        var stored = await _context.RefreshTokens.Include(rt => rt.User)
            .FirstOrDefaultAsync(rt => rt.TokenHash == hash);

        if (stored is null || stored.RevokedAt is not null || stored.ExpiresAt < DateTime.UtcNow)
            return null;

        stored.RevokedAt = DateTime.UtcNow;
        return stored;
    }

    /// <summary>
    /// Genera un nuevo refresh token para el usuario y lo guarda en la Cookie http 
    /// 
    /// <para>
    /// IMPORTANTE: el token se crea pero no se actualiza la BD, es responsabilidad del caller ejecutar _context.SaveChangesAsync()
    /// </para>
    /// </summary>
    /// <param name="user"></param>
    /// <param name="httpContext"></param>
    public void IssueRefreshToken(User user, HttpContext httpContext)   // User, no int; ya no necesita async
    {
        var (raw, hash) = GenerateRefreshToken();
        _context.RefreshTokens.Add(new RefreshToken
        {
            User = user,
            TokenHash = hash,
            DeviceInfo = httpContext.Request.Headers.UserAgent.ToString(),
            ExpiresAt = DateTime.UtcNow.AddDays(60)
        });

        //envío como parte las cookies para guardar de forma segura en el front
        httpContext.Response.Cookies.Append("refreshToken", raw, RefreshCookieOptions());
    }

    public CookieOptions RefreshCookieOptions()
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Expires = DateTime.UtcNow.AddDays(60),
            Path = "/api/auth"
        };
    }
}