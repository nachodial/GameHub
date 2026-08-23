using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public class ConfigurationConfig : IEntityTypeConfiguration<Configuration>
{
    public void Configure(EntityTypeBuilder<Configuration> builder)
    {
        builder.Property(c => c.Scope).HasConversion<string>();
        builder.Property(c => c.DataType).HasConversion<string>();

        builder.OwnsOne(c => c.Validation, v =>
        {
            v.Property(x => x.Regex).HasMaxLength(500);
        });
        // Explícito aunque ya es el default para una navegación nullable con NRT habilitado:
        builder.Navigation(c => c.Validation).IsRequired(false);

        // Options SÍ es una entidad independiente real, no owned — se consulta y referencia por su cuenta
        builder.HasMany(c => c.Options)
            .WithOne(o => o.Configuration)
            .HasForeignKey(o => o.ConfigId);
    }
}