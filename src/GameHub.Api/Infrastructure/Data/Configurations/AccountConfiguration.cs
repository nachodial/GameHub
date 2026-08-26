namespace GameHub.Infrastructure.Data.Configuration;

using GameHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.HasOne(x => x.User)
            .WithOne(x => x.Account)
            .HasForeignKey<Account>(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}