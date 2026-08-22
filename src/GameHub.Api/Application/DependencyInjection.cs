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

        return services;
    }
}