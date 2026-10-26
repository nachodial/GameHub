namespace GameHub.Infrastructure.Data.Configuration;

using GameHub.Domain.Entities.Games;
using Microsoft.EntityFrameworkCore;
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

        builder.Property(c => c.BoardState).HasColumnType("jsonb");

        //ConnectFourEngine.TryPlacePiece() es el unico punto en donde se modifica BoardState y lo muta por referencia
        //por lo que no es necesario hacer un comparador manual

        builder.Property(c => c.Version).IsRowVersion();
    }
}