using Microsoft.AspNetCore.Identity;
using GameHub.Domain.Entities;
using GameHub.Application.Auth.Services;
using GameHub.Application.Configuration.Services;
using GameHub.Application.Configuration.Validators;
using GameHub.Application.GameConfigurations.Services;
using GameHub.Application.Games.Services;
using GameHub.Application.MatchConfigurations.Services;
using GameHub.Application.Matches.Services;
using GameHub.Application.Participants.Services;
using GameHub.Application.Users.Services;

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
        services.AddScoped<GameService>();
        services.AddScoped<GameConfigurationService>();
        services.AddScoped<MatchService>();
        services.AddScoped<IPasswordHasher<Game>, PasswordHasher<Game>>();
        services.AddScoped<MatchParticipationService>();
        services.AddScoped<MatchLifecycleService>();
        services.AddScoped<MatchConfigurationService>();
        services.AddScoped<ParticipantService>();
        services.AddScoped<UserService>();

        //validación para los distintos tipos de datos en Configuration
        services.AddScoped<IConfigurationValueValidator, BooleanConfigurationValueValidator>();
        services.AddScoped<IConfigurationValueValidator, IntegerConfigurationValueValidator>();
        services.AddScoped<IConfigurationValueValidator, StringConfigurationValueValidator>();
        services.AddScoped<IConfigurationValueValidator, SelectConfigurationValueValidator>();
        services.AddScoped<ConfigurationValueValidatorFactory>();

        return services;
    }
}
