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

        builder.HasIndex(mc => new { mc.MatchId, mc.GameConfigurationId }).IsUnique();
    }
}
