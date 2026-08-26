namespace GameHub.Infrastructure.Data.Configuration;

using GameHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public class UserConfigurationValuesConfiguration : IEntityTypeConfiguration<UserConfigurationValues>
{
    public void Configure(EntityTypeBuilder<UserConfigurationValues> builder)
    {
        builder.HasOne(v => v.Configuration)
            .WithMany()
            .HasForeignKey(v => v.ConfigId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(v => v.User)
            .WithMany()
            .HasForeignKey(v => v.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(v => new { v.UserId, v.ConfigId }).IsUnique();
    }
}
