namespace GameHub.Infrastructure.Data.Configuration;

using GameHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public class MatchConfigurationConfig : IEntityTypeConfiguration<MatchConfiguration>
{
    public void Configure(EntityTypeBuilder<MatchConfiguration> builder)
    {
        builder.Property(mc => mc.Value).IsRequired();

        builder.HasOne(mc => mc.GameConfiguration)
            .WithMany(gc => gc.MatchConfigurations)
            .HasForeignKey(mc => mc.GameConfigurationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(mc => mc.Match)
            .WithMany(m => m.Configurations)
            .HasForeignKey(mc => mc.MatchId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(mc => new { mc.MatchId, mc.GameConfigurationId }).IsUnique();
    }
}