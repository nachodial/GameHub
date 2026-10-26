namespace GameHub.Infrastructure.Data.Configuration;

using GameHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public class MatchConfig : IEntityTypeConfiguration<Match>
{
    public void Configure(EntityTypeBuilder<Match> builder)
    {
        builder.Property(m => m.Status).HasConversion<string>();
        builder.Property(m => m.Visibility).HasConversion<string>();

        builder.Property(m => m.Revision).IsConcurrencyToken();

        builder.HasOne(m => m.Game)
            .WithMany(g => g.Matches)
            .HasForeignKey(m => m.GameId)
            .OnDelete(DeleteBehavior.Restrict);

        // Ciclo de FKs: Match.OwnerId -> Participant, y Participant.MatchId -> Match.
        builder.HasOne(m => m.Owner)
            .WithMany()
            .HasForeignKey(m => m.OwnerId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false);

        // Índices para el listado paginado (filtros + sort de MatchQuery.Sort).
        builder.HasIndex(m => m.CreatedAt);
        builder.HasIndex(m => m.Status);
        builder.HasIndex(m => m.EndedAt);
        builder.HasIndex(m => m.Visibility);

        builder.HasMany(m => m.Participants)
            .WithOne(p => p.Match)
            .HasForeignKey(p => p.MatchId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}