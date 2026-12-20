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

        var token = new JwtSecurityToken(
            issuer: _jwtOptions.Issuer,
            audience: _jwtOptions.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_jwtOptions.ExpiresInMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static (string token, string hash) GenerateRefreshToken()
    {
        var raw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));

        return (raw, hash);
    }

    public async Task<RefreshToken?> ConsumeRefreshTokenAsync(string rawToken)
    {
        var tokenHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
        var storedToken = await _context.RefreshTokens.Include(token => token.User)
            .SingleOrDefaultAsync(token => token.TokenHash == tokenHash);

        var currentTime = DateTime.UtcNow;
        if (storedToken is null || storedToken.RevokedAt is not null || storedToken.ExpiresAt <= currentTime)
            return null;

        storedToken.RevokedAt = currentTime;
        return storedToken;
    }

    public string PrepareRefreshToken(User user, string deviceInfo)
    {
        var (rawToken, tokenHash) = GenerateRefreshToken();
        _context.RefreshTokens.Add(new RefreshToken
        {
            User = user,
            TokenHash = tokenHash,
            DeviceInfo = deviceInfo,
            ExpiresAt = DateTime.UtcNow.AddDays(60)
        });
        return rawToken;
    }

    public async Task<bool> TrySaveTokenChangesAsync()
    {
        try
        {
            // RevokedAt protege el consumo y el reemplazo en el mismo SaveChanges.
            await _context.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateConcurrencyException conflict) when (conflict.Entries.All(entry => entry.Entity is RefreshToken))
        {
            _context.ChangeTracker.Clear();
            return false;
        }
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