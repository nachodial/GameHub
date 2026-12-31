namespace GameHub.Infrastructure.Data.Configuration;

using GameHub.Domain.Entities.Games;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public class ConnectFourInstanceConfig : IEntityTypeConfiguration<ConnectFourInstance>
{
    public void Configure(EntityTypeBuilder<ConnectFourInstance> builder)
    {
        builder.ToTable("instances", "connect_four_s1");
        builder.HasKey(c => c.MatchId);
        builder.HasOne(c => c.Match)
            .WithOne()
            .HasForeignKey<ConnectFourInstance>(c => c.MatchId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(c => c.BoardState).HasColumnType("jsonb");

        builder.Property(c => c.Version).IsRowVersion();
    }
}
