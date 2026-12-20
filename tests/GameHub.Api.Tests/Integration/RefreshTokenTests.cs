namespace GameHub.Tests.Integration;

using System.Security.Claims;
using GameHub.Application.Auth.DTOs;
using GameHub.Application.Auth.Services;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Configuration;
using GameHub.Infrastructure.Data;
using GameHub.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

public class RefreshTokenTests : IAsyncLifetime
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;
    private TestDb _database = null!;
    private ServiceProvider _services = null!;
    private string _originalToken = null!;
    private int _userId;

    public async ValueTask InitializeAsync()
    {
        _database = await TestDb.CreateAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => _database.NewContext());
        services.AddIdentityCore<Account>().AddEntityFrameworkStores<AppDbContext>();
        services.AddSingleton(Options.Create(new JwtOptions
        {
            Key = new string('x', 32), Issuer = "test", Audience = "test", ExpiresInMinutes = 5
        }));
        services.AddApplicationServices();
        _services = services.BuildServiceProvider();

        await using var scope = _services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var tokenService = scope.ServiceProvider.GetRequiredService<TokenService>();
        var user = new User { Nickname = "guest" };
        context.UserRoleAssignments.Add(new UserRoleAssignment { User = user, Role = UserRole.Guest });
        _originalToken = tokenService.PrepareRefreshToken(user, "original");
        await context.SaveChangesAsync(Cancellation);
        _userId = user.Id;
    }

    public async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        await _database.DisposeAsync();
    }

    private DefaultHttpContext CreateRequest()
    {
        var requestContext = new DefaultHttpContext();
        requestContext.Request.Headers.Cookie = $"refreshToken={Uri.EscapeDataString(_originalToken)}";
        return requestContext;
    }

    private async Task<int?> RefreshAsync(DefaultHttpContext request)
    {
        await using var scope = _services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<AuthService>();
        var result = await service.RefreshAccessTokenAsync(request);
        return Assert.IsAssignableFrom<IStatusCodeHttpResult>(result).StatusCode;
    }

    [Fact]
    public async Task Refresh_WhenTwoClientsRotate_OnlyWinnerWritesCookie()
    {
        var requests = new[] { CreateRequest(), CreateRequest() };
        var responses = await Task.WhenAll(RefreshAsync(requests[0]), RefreshAsync(requests[1]));
        Assert.Equal([200, 401], responses.Order().ToArray());
        Assert.Single(requests[Array.IndexOf(responses, 200)].Response.Headers.SetCookie);
        Assert.False(requests[Array.IndexOf(responses, 401)].Response.Headers.ContainsKey("Set-Cookie"));

        await using var context = _database.NewContext();
        var tokens = await context.RefreshTokens.ToListAsync(Cancellation);
        Assert.Equal(2, tokens.Count);
        Assert.Single(tokens, token => token.RevokedAt is null);
        Assert.NotNull(tokens.Single(token => token.DeviceInfo == "original").RevokedAt);
    }

    [Fact]
    public async Task Refresh_WhenInsertFails_RollsBackConsumption()
    {
        await _database.ExecuteAsync("""
            ALTER TABLE "RefreshTokens" ADD CONSTRAINT test_device CHECK ("DeviceInfo" = 'original')
            """);
        var request = CreateRequest();
        await Assert.ThrowsAsync<DbUpdateException>(() => RefreshAsync(request));
        Assert.False(request.Response.Headers.ContainsKey("Set-Cookie"));
        await using var context = _database.NewContext();
        Assert.Null((await context.RefreshTokens.SingleAsync(Cancellation)).RevokedAt);
    }

    [Fact]
    public async Task Refresh_WhenExpired_LeavesCookieAlone()
    {
        await _database.ExecuteAsync("""UPDATE "RefreshTokens" SET "ExpiresAt" = now()""");
        var request = CreateRequest();
        Assert.Equal(401, await RefreshAsync(request));
        Assert.False(request.Response.Headers.ContainsKey("Set-Cookie"));
    }

    [Fact]
    public async Task Refresh_WhenLogoutConsumedToken_RejectsReuse()
    {
        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AuthService>().LogoutAsync(CreateRequest());
        Assert.Equal(401, await RefreshAsync(CreateRequest()));
    }

    [Fact]
    public async Task Refresh_WhenLogoutCompetes_OnlyOneOperationConsumesTheToken()
    {
        await using var scope = _services.CreateAsyncScope();
        var logoutRequest = CreateRequest();
        var logout = scope.ServiceProvider.GetRequiredService<AuthService>().LogoutAsync(logoutRequest);
        var refresh = RefreshAsync(CreateRequest());
        await Task.WhenAll(logout, refresh);

        await using var verification = _database.NewContext();
        var activeTokens = await verification.RefreshTokens.CountAsync(token => token.RevokedAt == null, Cancellation);
        if (await refresh == 200)
        {
            Assert.Equal(1, activeTokens);
            Assert.False(logoutRequest.Response.Headers.ContainsKey("Set-Cookie"));
        }
        else
        {
            Assert.Equal(401, await refresh);
            Assert.Equal(0, activeTokens);
            Assert.True(logoutRequest.Response.Headers.ContainsKey("Set-Cookie"));
        }
    }

    [Fact]
    public async Task Register_WhenGuestOwnsRoom_PreservesIdentityAndSeat()
    {
        await using var setup = _database.NewContext();
        var creator = await setup.HubUsers.SingleAsync(Cancellation);
        var match = Match.TryCreateCustom(new Game(), creator, new FakeInternalGame(), requestedSeat: 2)!;
        setup.Matches.Add(match);
        await setup.SaveChangesAsync(Cancellation);
        match.LinkInitialOwner();
        await setup.SaveChangesAsync(Cancellation);

        await using var scope = _services.CreateAsyncScope();
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", _userId.ToString())]));
        var request = new RegisterRequest("player@example.com", "Abcd1234!", "registered");
        var result = await scope.ServiceProvider.GetRequiredService<AuthService>().RegisterAsync(principal, request);
        Assert.Equal(200, Assert.IsAssignableFrom<IStatusCodeHttpResult>(result).StatusCode);
        await using var verification = _database.NewContext();
        var owner = (await verification.Matches.Include(item => item.Owner).SingleAsync(Cancellation)).Owner!;
        Assert.Equal(_userId, owner.UserId);
        Assert.Equal(2, owner.Seat);
        Assert.Equal(_userId, (await verification.Users.SingleAsync(Cancellation)).UserId);
        Assert.Equal(UserRole.Player, (await verification.UserRoleAssignments.SingleAsync(Cancellation)).Role);
    }
}
