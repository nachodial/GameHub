namespace GameHub.Application.Auth.Services;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using GameHub.Application.Auth.DTOs;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using GameHub.Infrastructure.Extensions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;

public class AuthService(
    UserManager<Account> userManager,
    AppDbContext context,
    TokenService tokenService,
    UserRoleService userRoleService,
    ILogger<AuthService> logger
    )
{
    private readonly UserManager<Account> _userManager = userManager;
    private readonly AppDbContext _context = context;
    private readonly TokenService _tokenService = tokenService;
    private readonly UserRoleService _roleService = userRoleService;
    private readonly ILogger<AuthService> _logger = logger;

    public async Task<IResult> RegisterGuest(HttpContext httpContext)
    {
        const int maxAttempts = 5;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            var user = new User { Nickname = NicknameGenerator.GenerateRandomNickname() };
            _context.HubUsers.Add(user);
            _context.UserRoleAssignments.Add(new UserRoleAssignment { User = user, Role = UserRole.Guest });
            var refreshToken = _tokenService.PrepareRefreshToken(user, httpContext.Request.Headers.UserAgent.ToString());
            try
            {
                await _context.SaveChangesAsync();
                httpContext.Response.Cookies.Append("refreshToken", refreshToken, _tokenService.RefreshCookieOptions());
                return Results.Ok(new { token = _tokenService.GenerateAccessToken(user, [UserRole.Guest]) });
            }
            catch (DbUpdateException)
            {
                _context.ChangeTracker.Clear();   // descarta lo que falló
            }
        }

        return Results.Conflict();
    }

    public async Task<IResult> LoginAsync(HttpContext httpContext, LoginRequest req)
    {
        var normalizedEmail = _userManager.NormalizeEmail(req.Email);

        var account = await _context.Users
            .Include(a => a.User)
            .FirstOrDefaultAsync(a => a.NormalizedEmail == normalizedEmail);

        if (account is null || !await _userManager.CheckPasswordAsync(account, req.Password))
            return Results.Unauthorized();

        var roles = await _roleService.GetRolesAsync(account.User.Id);
        var token = _tokenService.GenerateAccessToken(account.User, roles);

        var refreshToken = _tokenService.PrepareRefreshToken(account.User, httpContext.Request.Headers.UserAgent.ToString());
        await _context.SaveChangesAsync();
        httpContext.Response.Cookies.Append("refreshToken", refreshToken, _tokenService.RefreshCookieOptions());

        return Results.Ok(new AuthResponse(
            token,
            new UserDto(
                account.User.Id,
                account.User.Account?.Email,
                account.User.Nickname,
                account.User.Avatar,
                roles.Select(role => role.ToString()).ToList()
            )
        ));
    }

    public async Task<IResult> RegisterAsync(ClaimsPrincipal principal, RegisterRequest req)
    {
        var userId = principal.GetUserId();
        var user = await _context.HubUsers.Include(u => u.Account).FirstOrDefaultAsync(u => u.Id == userId);

        if (user is null)
            return Results.Unauthorized();

        if (user.Account is not null)
            return Results.Conflict("Ya tienes una cuenta registrada");

        bool nicknameInUse = await _context.HubUsers.Where(u => u.Nickname.ToLower() == req.Nickname.ToLower() && u.Id != user.Id).AnyAsync();

        if (nicknameInUse)
            return Results.Conflict("Ya existe un usuario con ese nickname");

        if (!string.Equals(user.Nickname, req.Nickname, StringComparison.OrdinalIgnoreCase))
            user.Nickname = req.Nickname;

        //dentro de una transacción ya que CreateAsync crea en el momento
        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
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
            await transaction.CommitAsync();
        }
        catch (DbUpdateException)
        {
            transaction.Rollback();
            return Results.Conflict("Ya hay un usuario con esos datos");
        }
        catch (Exception)
        {
            transaction.Rollback();
            throw;
        }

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

        var roles = await _roleService.GetRolesAsync(user.Id);

        return Results.Ok(
            new UserDto(
                user.Id,
                user.Account?.Email,
                user.Nickname,
                user.Avatar,
                roles.Select(role => role.ToString()).ToList()
            )
        );
    }

    public async Task<IResult> LogoutAsync(HttpContext httpContext)
    {
        if (!httpContext.Request.Cookies.TryGetValue("refreshToken", out var rawToken) || string.IsNullOrWhiteSpace(rawToken))
        {
            return Results.Ok();
        }

        if (await _tokenService.ConsumeRefreshTokenAsync(rawToken) is null || !await _tokenService.TrySaveTokenChangesAsync())
            return Results.Ok();

        httpContext.Response.Cookies.Delete("refreshToken", _tokenService.RefreshCookieOptions());
        return Results.Ok();
    }

    public async Task<IResult> RefreshAccessTokenAsync(HttpContext httpContext)
    {
        if (!httpContext.Request.Cookies.TryGetValue("refreshToken", out var rawToken) || string.IsNullOrWhiteSpace(rawToken))
            return Results.Unauthorized();

        var storedToken = await _tokenService.ConsumeRefreshTokenAsync(rawToken);
        if (storedToken is null)
            return Results.Unauthorized();

        var roles = await _roleService.GetRolesAsync(storedToken.UserId);
        var token = _tokenService.GenerateAccessToken(storedToken.User, roles);

        var replacement = _tokenService.PrepareRefreshToken(storedToken.User, httpContext.Request.Headers.UserAgent.ToString());
        if (!await _tokenService.TrySaveTokenChangesAsync())
            return Results.Unauthorized();

        httpContext.Response.Cookies.Append("refreshToken", replacement, _tokenService.RefreshCookieOptions());
        return Results.Ok(new { token });
    }
}