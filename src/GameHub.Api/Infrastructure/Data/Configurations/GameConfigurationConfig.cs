namespace GameHub.Infrastructure.Data.Configuration;

using GameHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public class GameConfigurationConfig : IEntityTypeConfiguration<GameConfiguration>
{
    public void Configure(EntityTypeBuilder<GameConfiguration> builder)
    {
        builder.HasOne(gc => gc.Configuration)
            .WithMany()
            .HasForeignKey(gc => gc.ConfigId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(gc => gc.Game)
            .WithMany(g => g.Configurations)
            .HasForeignKey(gc => gc.GameId)
            .OnDelete(DeleteBehavior.Cascade);

        // Evita asignar la misma Configuration dos veces al mismo Game.
        builder.HasIndex(gc => new { gc.GameId, gc.ConfigId }).IsUnique();
    }
}