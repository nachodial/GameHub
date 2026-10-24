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

        builder.HasOne(m => m.Game)
            .WithMany(g => g.Matches)
            .HasForeignKey(m => m.GameId)
            .OnDelete(DeleteBehavior.Restrict);

        // Ciclo de FKs: Match.OwnerId -> Participant, y Participant.MatchId -> Match.
        // Para crear una Match con Owner necesitás: 1) insertar Match sin owner, 2) insertar el
        // Participant con el MatchId ya generado, 3) recién ahí setear Match.OwnerId — no se puede
        // insertar todo en un solo grafo sin ese orden. Restrict evita que EF intente una cascada
        // circular al borrar, pero probá explícitamente el flujo de borrado de una Match con Owner
        // seteado antes de asumir que anda: los ciclos de FK son una fuente clásica de sorpresas.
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