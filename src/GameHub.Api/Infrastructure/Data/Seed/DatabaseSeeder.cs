namespace GameHub.Infrastructure.Data.Seed;

using GameHub.Domain.Constants;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;

public class DatabaseSeeder(
    ILogger<DatabaseSeeder> logger,
    AppDbContext context)
{
    public async Task SeedAsync()
    {
        await using var transaction =
            await context.Database.BeginTransactionAsync();

        try
        {
            var guestUser = await SeedGuestUserAsync();
            var connectFour = await SeedConnectFourGameAsync();
            var soundConfig = await SeedUserSoundConfigAsync();
            var boardThemeConfig = await SeedGameBoardThemeConfigAsync();

            await LinkConfigurationsAsync(connectFour, boardThemeConfig, guestUser, soundConfig);

            await context.SaveChangesAsync();
            await transaction.CommitAsync();

            logger.LogInformation("Seed completo.");
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    // ─────────────────────────────────────────
    // Usuario invitado (sin Account)
    // ─────────────────────────────────────────
    private async Task<User> SeedGuestUserAsync()
    {
        var guest = await context.HubUsers.FirstOrDefaultAsync(u => u.Nickname == "guest-demo");
        if (guest is not null)
            return guest;

        guest = new User { Nickname = "guest-demo" };
        context.HubUsers.Add(guest);
        context.UserRoleAssignments.Add(new UserRoleAssignment { User = guest, Role = UserRole.Guest });

        logger.LogInformation("Usuario invitado de demo creado");
        return guest;
    }

    // ─────────────────────────────────────────
    // Juego: 4 en línea
    // ─────────────────────────────────────────
    private async Task<Game> SeedConnectFourGameAsync()
    {
        var game = await context.Set<Game>().FirstOrDefaultAsync(g => g.Slug == GameModuleKeys.ConnectFour);
        if (game is not null)
            return game;

        game = new Game
        {
            Name = GameModuleKeys.ConnectFour,
            DisplayName = "4 en línea",
            Slug = GameModuleKeys.ConnectFour,
            Description = "Conecta 4 fichas en línea antes que tu oponente.",
            Instructions = "Elegí una columna para soltar tu ficha. Gana quien conecte 4 en línea, horizontal, vertical o diagonal.",
            MinPlayers = 2,
            MaxPlayers = 2,
            MaxDuration = TimeSpan.FromMinutes(15),
            Version = 1,
            GameModule = GameModuleKeys.ConnectFour,
            HostingMode = GameHostingMode.InProcess,
            Hidden = false
        };

        context.Set<Game>().Add(game);
        logger.LogInformation("Juego '4 en línea' creado");
        return game;
    }

    // ─────────────────────────────────────────
    // Configuración de usuario (Scope: User)
    // ─────────────────────────────────────────
    private async Task<Configuration> SeedUserSoundConfigAsync()
    {
        var config = await context.Set<Configuration>()
            .FirstOrDefaultAsync(c => c.Scope == ConfigurationScope.User && c.Name == "sound-enabled");
        if (config is not null)
            return config;

        config = new Configuration
        {
            Scope = ConfigurationScope.User,
            Name = "sound-enabled",
            DisplayName = "Sonido activado",
            Description = "Activa o desactiva los efectos de sonido.",
            DataType = ConfigurationDataType.Boolean,
            DefaultValue = "true",
            Order = 1
        };

        context.Set<Configuration>().Add(config);
        logger.LogInformation("Configuración de usuario 'sound-enabled' creada");
        return config;
    }

    // ─────────────────────────────────────────
    // Configuración de juego (Scope: Game)
    // ─────────────────────────────────────────
    private async Task<Configuration> SeedGameBoardThemeConfigAsync()
    {
        var config = await context.Set<Configuration>()
            .Include(c => c.Options)
            .FirstOrDefaultAsync(c => c.Scope == ConfigurationScope.Match && c.Name == "board-theme");
        if (config is not null)
            return config;

        config = new Configuration
        {
            Scope = ConfigurationScope.Match,
            Name = "board-theme",
            DisplayName = "Tema del tablero",
            Description = "Estilo visual del tablero de juego.",
            DataType = ConfigurationDataType.Select,
            // Sin DefaultValue: SelectConfigurationValueValidator compara contra
            // ConfigurationOption.Id, que no existe hasta el primer SaveChanges.
            // Seteá el default en un paso posterior si lo necesitás resuelto acá.
            Order = 1,
            Options =
            [
                new ConfigurationOption { Name = "classic", DisplayName = "Clásico", Order = 1 },
                new ConfigurationOption { Name = "dark", DisplayName = "Oscuro", Order = 2 }
            ]
        };

        context.Set<Configuration>().Add(config);
        logger.LogInformation("Configuración de juego 'board-theme' creada");
        return config;
    }

    // ─────────────────────────────────────────
    // Vincular configuraciones a Game y a Users
    // ─────────────────────────────────────────
    private async Task LinkConfigurationsAsync(
        Game game,
        Configuration gameConfig,
        User guest,
        Configuration userConfig)
    {
        // Los .Id son 0 si la entidad recién se creó en memoria (aún no hubo SaveChanges),
        // en cuyo caso el vínculo no puede existir todavía — se evita el AnyAsync innecesario.
        var gameConfigLinked = game.Id != 0 && gameConfig.Id != 0 &&
            await context.Set<GameConfiguration>()
                .AnyAsync(gc => gc.GameId == game.Id && gc.ConfigId == gameConfig.Id);

        if (!gameConfigLinked)
        {
            context.Set<GameConfiguration>().Add(new GameConfiguration
            {
                Game = game,
                Configuration = gameConfig
            });
            logger.LogInformation("Configuración 'board-theme' asignada al juego 4 en línea");
        }

        await AssignUserConfigValueAsync(guest, userConfig, "true");
    }

    private async Task AssignUserConfigValueAsync(User user, Configuration config, string value)
    {
        var exists = user.Id != 0 && config.Id != 0 &&
            await context.Set<UserConfigurationValues>()
                .AnyAsync(v => v.UserId == user.Id && v.ConfigId == config.Id);

        if (exists)
            return;

        context.Set<UserConfigurationValues>().Add(new UserConfigurationValues
        {
            User = user,
            Configuration = config,
            Value = value
        });

        logger.LogInformation("Configuración 'sound-enabled' asignada a {Nickname}", user.Nickname);
    }
}