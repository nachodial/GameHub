namespace GameHub.Infrastructure.Extensions;

using GameHub.Infrastructure.Data;
using GameHub.Infrastructure.Data.Seed;
using Microsoft.EntityFrameworkCore;

public static class MigrationExtensions
{
    public static async Task MigrateAndSeedAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await db.Database.MigrateAsync();   // aplica migraciones pendientes

        if (app.Environment.IsDevelopment())
        {
            var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();
            await seeder.SeedAsync();
        }
    }
}