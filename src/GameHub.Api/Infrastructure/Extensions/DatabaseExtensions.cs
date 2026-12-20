namespace GameHub.Infrastructure.Extensions;

using GameHub.Infrastructure.Data;
using GameHub.Infrastructure.Data.Seed;
using Microsoft.EntityFrameworkCore;
using Npgsql;

public static class DatabaseExtensions
{
    public static NpgsqlDataSource CreateDataSource(string connectionString)
        => new NpgsqlDataSourceBuilder(connectionString).EnableDynamicJson().Build();

    public static IServiceCollection AddDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(_ => CreateDataSource(configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("Falta la conexión a PostgreSQL.")));
        services.AddDbContext<AppDbContext>((provider, options) =>
            options.UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>()));

        services.AddScoped<DatabaseSeeder>();

        return services;
    }
}