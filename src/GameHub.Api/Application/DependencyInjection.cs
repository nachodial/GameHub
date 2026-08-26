using GameHub.Application.Auth.Services;
using GameHub.Application.Configuration.Services;
using GameHub.Application.Configuration.Validators;

public static class DependencyInjection
{
    /// <summary>
    /// Agrega los servicios (scoped, transient, singleton) del sistemas en un punto unificado
    /// </summary>
    /// <param name="services"></param>
    /// <returns></returns>
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<AuthService>();
        services.AddScoped<TokenService>();
        services.AddScoped<UserRoleService>();
        services.AddScoped<ConfigurationService>();
        services.AddScoped<GameHub.Application.Games.Services.GameService>();
        services.AddScoped<GameHub.Application.GameConfigurations.Services.GameConfigurationService>();
        services.AddScoped<GameHub.Application.Matches.Services.MatchService>();
        services.AddScoped<GameHub.Application.MatchConfigurations.Services.MatchConfigurationService>();
        services.AddScoped<GameHub.Application.Participants.Services.ParticipantService>();

        //validación para los distintos tipos de datos en Configuration
        services.AddScoped<IConfigurationValueValidator, BooleanConfigurationValueValidator>();
        services.AddScoped<IConfigurationValueValidator, IntegerConfigurationValueValidator>();
        services.AddScoped<IConfigurationValueValidator, StringConfigurationValueValidator>();
        services.AddScoped<IConfigurationValueValidator, SelectConfigurationValueValidator>();
        services.AddScoped<ConfigurationValueValidatorFactory>();

        return services;
    }
}
