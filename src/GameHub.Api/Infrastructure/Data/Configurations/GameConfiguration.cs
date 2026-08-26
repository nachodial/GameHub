namespace GameHub.Infrastructure.Data.Configuration;

using GameHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public class GameConfig : IEntityTypeConfiguration<Game>
{
    public void Configure(EntityTypeBuilder<Game> builder)
    {
        builder.Property(g => g.Name).HasMaxLength(100).IsRequired();
        builder.Property(g => g.DisplayName).HasMaxLength(150).IsRequired();
        builder.Property(g => g.Slug).HasMaxLength(150).IsRequired();
        builder.Property(g => g.GameModule).HasMaxLength(100).IsRequired();
        builder.Property(g => g.HostingMode).HasConversion<string>();

        builder.HasIndex(g => g.Slug).IsUnique();

        builder.HasIndex(g => new { g.Name, g.Version }).IsUnique();

        builder.HasMany(g => g.Configurations)
            .WithOne(gc => gc.Game)
            .HasForeignKey(gc => gc.GameId)
            .OnDelete(DeleteBehavior.Cascade);

        // Restrict, no Cascade: borrar un Game no debería poder arrastrar partidas ya jugadas (historial).
        builder.HasMany(g => g.Matches)
            .WithOne(m => m.Game)
            .HasForeignKey(m => m.GameId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}