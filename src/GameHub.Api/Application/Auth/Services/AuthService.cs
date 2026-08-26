namespace GameHub.Application.Auth.Services;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using GameHub.Application.Auth.DTOs;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;

public class AuthService
{
    private readonly UserManager<Account> _userManager;
    private readonly AppDbContext _context;
    private readonly TokenService _tokenService;
    private readonly UserRoleService _roleService;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        UserManager<Account> userManager,
        AppDbContext context,
        TokenService tokenService,
        UserRoleService userRoleService,
        ILogger<AuthService> logger
        )
    {
        _userManager = userManager;
        _context = context;
        _tokenService = tokenService;
        _roleService = userRoleService;
        _logger = logger;
    }

    public async Task<IResult> RegisterGuest(HttpContext httpContext)
    {
        var user = new User
        {
            Nickname = NicknameGenerator.GenerateRandomNickname()
        };

        _context.HubUsers.Add(user);
        _context.UserRoleAssignments.Add(new UserRoleAssignment { User = user, Role = UserRole.Guest });

        var (rawRefresh, hash) = _tokenService.GenerateRefreshToken();
        _context.RefreshTokens.Add(new RefreshToken
        {
            User = user,
            TokenHash = hash,
            ExpiresAt = DateTime.UtcNow.AddDays(60),
            DeviceInfo = httpContext.Request.Headers.UserAgent.ToString()
        });
        await _context.SaveChangesAsync();

        var token = _tokenService.GenerateAccessToken(user, [UserRole.Guest]);

        //envío como parte las cookies para guardar de forma segura en el front
        httpContext.Response.Cookies.Append("refreshToken", rawRefresh, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Expires = DateTime.UtcNow.AddDays(60)
        });

        return Results.Ok(new { token });
    }

    public async Task<IResult> LoginAsync(LoginRequest req)
    {
        var normalizedEmail = _userManager.NormalizeEmail(req.Email);

        var account = await _context.Users
            .Include(a => a.User)
            .FirstOrDefaultAsync(a => a.NormalizedEmail == normalizedEmail);

        if (account is null || !await _userManager.CheckPasswordAsync(account, req.Password))
            return Results.Unauthorized();

        var roles = await _roleService.GetRolesAsync(account.User.Id);
        var token = _tokenService.GenerateAccessToken(account.User, roles);

        return Results.Ok(new { token });
    }

    public async Task<IResult> RegisterAsync(ClaimsPrincipal principal, RegisterRequest req)
    {
        var userId = int.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
        var user = await _context.HubUsers.Include(u => u.Account).FirstOrDefaultAsync(u => u.Id == userId);

        if (user is null)
            return Results.Unauthorized();

        if (user.Account is not null)
            return Results.Conflict("Ya tienes una cuenta registrada");

        bool nicknameInUse = await _context.HubUsers.Where(u => u.Nickname == req.Nickname && u.Id != user.Id).AnyAsync();

        if (nicknameInUse)
            return Results.Conflict("Ya existe un usuario con ese nickname");

        if (!string.Equals(user.Nickname, req.Nickname, StringComparison.OrdinalIgnoreCase))
            user.Nickname = req.Nickname;

        var account = new Account
        {
            UserName = req.Email,
            Email = req.Email,
            UserId = userId,
            EmailConfirmed = true   // TODO: en prod esto lo manejaría un flujo de verificación
        };
        var result = await _userManager.CreateAsync(account, req.Password);
        if (!result.Succeeded)
            return Results.ValidationProblem(
                result.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));

        var guestRole = await _context.UserRoleAssignments
            .Where(ura => ura.UserId == user.Id)
            .Where(ura => ura.Role == UserRole.Guest)
            .FirstOrDefaultAsync();

        if (guestRole != null)
        {
            _context.UserRoleAssignments.Remove(guestRole);
        }

        _roleService.AssignRole(user.Id, UserRole.Player);
        await _context.SaveChangesAsync();

        var newToken = _tokenService.GenerateAccessToken(user, [UserRole.Player]);
        return Results.Ok(new { token = newToken });
    }

    public async Task<IResult> GetMeAsync(ClaimsPrincipal principal)
    {
        var sub = principal.FindFirstValue(JwtRegisteredClaimNames.Sub);

        if (!int.TryParse(sub, out int userId))
            return Results.BadRequest();

        var user = await _context.HubUsers
            .Include(u => u.Account)
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user is null)
            return Results.Unauthorized();

        var isGuest =
            bool.TryParse(
                principal.FindFirstValue("isGuest"),
                out var guest) && guest;

        return Results.Ok(new
        {
            user.Id,
            user.Account?.Email,
            user.Nickname,
            isGuest
        });
    }

    public async Task<IResult> RefreshAccessToken(HttpContext httpContext)
    {
        if (!httpContext.Request.Cookies.TryGetValue("refreshToken", out var raw))
            return Results.Unauthorized();

        var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
        var stored = await _context.RefreshTokens
            .Include(rt => rt.User)
            .ThenInclude(u => u.Account)
            .FirstOrDefaultAsync(rt => rt.TokenHash == hash);

        if (stored is null || stored.RevokedAt is not null || stored.ExpiresAt < DateTime.UtcNow)
            return Results.Unauthorized();

        stored.RevokedAt = DateTime.UtcNow;
        var (newRaw, newHash) = _tokenService.GenerateRefreshToken();
        _context.RefreshTokens.Add(new RefreshToken
        {
            UserId = stored.UserId,
            TokenHash = newHash,
            ExpiresAt = DateTime.UtcNow.AddDays(60)
        });
        await _context.SaveChangesAsync();

        httpContext.Response.Cookies.Append("refreshToken", newRaw, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax
        });

        var roles = await _roleService.GetRolesAsync(stored.User.Id);
        var token = _tokenService.GenerateAccessToken(stored.User, roles);

        return Results.Ok(new { token });
    }
}