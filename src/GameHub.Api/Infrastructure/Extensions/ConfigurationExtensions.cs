namespace GameHub.Infrastructure.Extensions;

using GameHub.Infrastructure.Configuration;

public static class ConfigurationExtensions
{
    public static IServiceCollection AddConfiguration(this IServiceCollection services, IConfiguration configuration)
    {
        foreach (var name in new[] { "Postgres", "Redis" })
        {
            if (string.IsNullOrWhiteSpace(configuration.GetConnectionString(name)))
                throw new InvalidOperationException($"Falta configurar ConnectionStrings:{name}.");
        }

        var key = configuration["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(key) || System.Text.Encoding.UTF8.GetByteCount(key) < 32)
            throw new InvalidOperationException("Configurá Jwt:Key con al menos 32 bytes para HS256.");

        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services;
    }
}