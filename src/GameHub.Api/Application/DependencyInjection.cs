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

        //validación para los distintos tipos de datos en Configuration
        services.AddScoped<IConfigurationValueValidator, BooleanConfigurationValueValidator>();
        services.AddScoped<IConfigurationValueValidator, IntegerConfigurationValueValidator>();
        services.AddScoped<IConfigurationValueValidator, StringConfigurationValueValidator>();
        services.AddScoped<IConfigurationValueValidator, SelectConfigurationValueValidator>();
        services.AddScoped<ConfigurationValueValidatorFactory>();

        return services;
    }
}
