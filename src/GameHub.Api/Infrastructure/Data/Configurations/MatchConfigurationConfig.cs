namespace GameHub.Infrastructure.Data.Configuration;

using GameHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public class MatchConfigurationConfig : IEntityTypeConfiguration<MatchConfiguration>
{
    public void Configure(EntityTypeBuilder<MatchConfiguration> builder)
    {
        builder.Property(mc => mc.Value).IsRequired();

        builder.Property(mc => mc.Name).HasMaxLength(100);
        builder.Property(mc => mc.DisplayName).HasMaxLength(160);
        builder.Property(mc => mc.DataType).HasConversion<string>();
        builder.Property(mc => mc.OptionName).HasMaxLength(100);
        builder.Property(mc => mc.OptionDisplayName).HasMaxLength(160);
        builder.HasIndex(mc => mc.GameConfigurationId);
        builder.HasIndex(mc => new { mc.MatchId, mc.GameConfigurationId }).IsUnique();
    }
}
