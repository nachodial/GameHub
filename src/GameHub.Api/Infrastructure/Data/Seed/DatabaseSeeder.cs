namespace GameHub.Infrastructure.Data.Seed;

using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

public class DatabaseSeeder(
    UserManager<Account> userManager,
    ILogger<DatabaseSeeder> logger,
    AppDbContext context)
{
    public async Task SeedAsync()
    {
        await using var transaction =
            await context.Database.BeginTransactionAsync();

        try
        {
            const string email = "admin@example.com";
            const string password = "Password123!";
            const UserRole role = UserRole.Admin;

            var account = await userManager.FindByEmailAsync(email);

            // ─────────────────────────────────────────
            // Crear usuario si no existe
            // ─────────────────────────────────────────
            if (account is null)
            {
                var user = new User
                {
                    Nickname = "adminNick"
                };

                context.HubUsers.Add(user);

                account = new Account
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    User = user
                };

                var result = await userManager.CreateAsync(account, password);

                if (!result.Succeeded)
                {
                    throw new InvalidOperationException(
                        string.Join(
                            ", ",
                            result.Errors.Select(e => e.Description)));
                }

                logger.LogInformation(
                    "Cuenta de administrador creada: {Email}",
                    email);
            }

            // ─────────────────────────────────────────
            // Obtener el User del Hub
            // ─────────────────────────────────────────
            var userEntity = await context.HubUsers
                .FirstOrDefaultAsync(u => u.Id == account.UserId);

            if (userEntity is null)
            {
                throw new InvalidOperationException(
                    $"No se encontró el User asociado a la cuenta {email}.");
            }

            // ─────────────────────────────────────────
            // Asignar rol si todavía no existe
            // ─────────────────────────────────────────
            var hasRole = await context.UserRoleAssignments
                .AnyAsync(x =>
                    x.UserId == userEntity.Id &&
                    x.Role == role);

            if (!hasRole)
            {
                context.UserRoleAssignments.Add(
                    new UserRoleAssignment
                    {
                        UserId = userEntity.Id,
                        Role = role
                    });

                await context.SaveChangesAsync();

                logger.LogInformation(
                    "Rol {Role} asignado al usuario {Email}",
                    role,
                    email);
            }

            await transaction.CommitAsync();

            logger.LogInformation(
                "Seed de administrador completado para {Email}",
                email);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }
}