namespace GameHub.Infrastructure.Extensions;

public static class CorsExtensions
{
    public static IServiceCollection SetupCors(this IServiceCollection services, IConfiguration configuration)
    {
        var allowedOrigins = configuration
            .GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        Console.WriteLine($"Allowed Origins: {string.Join(", ", allowedOrigins)}");
        services.AddCors(opt => opt.AddPolicy("DefaultPolicy", policy =>
            policy.WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials()));

        return services;
    }
}