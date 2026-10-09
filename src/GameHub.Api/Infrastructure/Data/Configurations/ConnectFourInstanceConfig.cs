namespace GameHub.Infrastructure.Data.Configuration;

using System.Text.Json;
using GameHub.Domain.Entities.Games;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public class ConnectFourInstanceConfig : IEntityTypeConfiguration<ConnectFourInstance>
{
    public void Configure(EntityTypeBuilder<ConnectFourInstance> builder)
    {
        builder.HasKey(c => c.MatchId);
        builder.HasOne(c => c.Match)
            .WithOne()
            .HasForeignKey<ConnectFourInstance>(c => c.MatchId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(c => c.BoardState).HasColumnType("jsonb"); // Postgres

        builder.Property(c => c.BoardState)
            .HasColumnType("jsonb")
            .Metadata.SetValueComparer(new ValueComparer<int[][]>(
                (a, b) => a.SequenceEqual(b), //equality
                v => v.GetHashCode(), // hash code
                v => v)); //snapshot

        builder.Property(c => c.Version).IsRowVersion();
    }
}