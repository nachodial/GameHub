namespace GameHub.Infrastructure.Extensions;

using GameHub.Infrastructure.Data;
using GameHub.Infrastructure.Data.Seed;
using Microsoft.EntityFrameworkCore;

public static class DatabaseExtensions
{
    public static IServiceCollection AddDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AppDbContext>(opt =>
            opt.UseNpgsql(configuration.GetConnectionString("Postgres")));

        services.AddScoped<DatabaseSeeder>();

        return services;
    }
}