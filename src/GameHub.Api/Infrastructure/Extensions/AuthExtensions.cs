namespace GameHub.Infrastructure.Extensions;

using System.Text;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

public static class AuthExtensions
{
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        // identity
        services.AddIdentityCore<Account>(opt =>
            {
                opt.Password.RequiredLength = 8;
                opt.User.RequireUniqueEmail = true;
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        // JWT
        var jwtSection = configuration.GetSection("Jwt");
        services.AddAuthentication(opt =>
            {
                opt.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                opt.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(opt =>
            {
                opt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwtSection["Issuer"],
                    ValidAudience = jwtSection["Audience"],
                    RoleClaimType = "role",
                    ClockSkew = TimeSpan.FromSeconds(10),
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(jwtSection["Key"]!)),
                };
                opt.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(accessToken) && context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                        {
                            context.Token = accessToken;
                        }
                        return Task.CompletedTask;
                    }
                };
                opt.MapInboundClaims = false;
            });

        // autorización
        services.AddAuthorizationBuilder()
            .AddPolicy(UserRole.Admin.ToString(), p => p.RequireRole(UserRole.Admin.ToString()))
            .AddPolicy(UserRole.Player.ToString(), p => p.RequireRole(UserRole.Player.ToString(), UserRole.Admin.ToString()))
            .AddPolicy(UserRole.Guest.ToString(), p => p.RequireRole(UserRole.Guest.ToString(), UserRole.Player.ToString(), UserRole.Admin.ToString()));

        return services;
    }
}