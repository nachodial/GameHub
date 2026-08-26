namespace GameHub.Infrastructure.Data.Configuration;

using GameHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public class ConfigurationOptionConfig : IEntityTypeConfiguration<ConfigurationOption>
{
    public void Configure(EntityTypeBuilder<ConfigurationOption> builder)
    {
        builder.ToTable("ConfigurationOptions");

        builder.Property(o => o.Name).HasMaxLength(100);
        builder.Property(o => o.DisplayName).HasMaxLength(160);
        builder.Property(o => o.Description).HasMaxLength(500);

        builder.HasIndex(o => new { o.ConfigId, o.Name }).IsUnique();
    }
}
