namespace GameHub.Tests.Infrastructure.ConnectFourV2;

using GameHub.Domain.Entities;
using GameHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

internal sealed class MoveHistory
{
    public int MatchId { get; set; }
    public Match Match { get; set; } = null!;
    public int[] Columns { get; set; } = [];
}

internal sealed class MoveHistoryContext(NpgsqlDataSource source) : AppDbContext(
    new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(source, postgres => postgres
        .MigrationsAssembly(typeof(MoveHistoryContext).Assembly)
        .MigrationsHistoryTable("__EFMigrationsHistory", Schema)).Options)
{
    public const string Schema = "connect_four_s2";

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        var history = builder.Entity<MoveHistory>();
        history.ToTable("instances", Schema);
        history.HasKey(item => item.MatchId);
        history.HasOne(item => item.Match).WithOne().HasForeignKey<MoveHistory>(item => item.MatchId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
