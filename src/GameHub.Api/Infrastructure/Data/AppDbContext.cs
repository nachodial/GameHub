using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

public class AppDbContext : IdentityUserContext<Account, int>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> HubUsers => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<LoginToken> LoginTokens => Set<LoginToken>();
    public DbSet<UserRoleAssignment> UserRoleAssignments => Set<UserRoleAssignment>();
    public DbSet<Configuration> Configurations => Set<Configuration>();
    public DbSet<UserConfigurationValues> UserConfigurationValues => Set<UserConfigurationValues>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        //aplicar las configuraciones de modelos (Infrastructure/Data/configuration/...cs)
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        builder.Entity<Account>()
            .ToTable("Accounts");
        builder.Entity<User>()
            .ToTable("Users");

        // Remover los prefijos "AspNet"
        foreach (var entity in builder.Model.GetEntityTypes())
        {
            var tableName = entity.GetTableName();
            if (tableName != null && tableName.StartsWith("AspNet"))
            {
                // Quitamos el prefijo "AspNet" (ej: AspNetUsers -> Users)
                var newTableName = tableName.Replace("AspNet", "");
                entity.SetTableName(newTableName);
            }
        }

    }
}