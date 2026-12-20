namespace GameHub.Tests.Integration;

using GameHub.Application.Configuration.DTOs;
using GameHub.Application.Configuration.Services;
using GameHub.Application.GameConfigurations.DTOs;
using GameHub.Application.GameConfigurations.Services;
using GameHub.Application.MatchConfigurations.Services;
using GameHub.Application.Matches.DTOs;
using GameHub.Application.Matches.Services;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data.Seed;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

public partial class MatchFlowTests
{
    private async Task<GameConfiguration> AddSettingAsync(Configuration definition)
    {
        await using var context = _database.NewContext();
        var setting = new GameConfiguration { GameId = _gameId, Configuration = definition };
        context.GameConfigurations.Add(setting);
        await context.SaveChangesAsync(Cancellation);
        return setting;
    }

    private async Task<MatchOperationResult> CreateWithSettingsAsync(params MatchConfigurationRequest[] settings)
    {
        await using var scope = _services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<MatchService>();
        var request = new CreateCustomMatchRequest(_gameId, MatchVisibility.Public, null, null, settings);
        return await service.CreateCustomMatchAsync(request, _ownerId, Cancellation);
    }

    [Fact]
    public async Task CreateMatch_ResolvesDefaultsAndValidatesSuppliedValuesBeforeWriting()
    {
        var setting = await AddSettingAsync(new Configuration
        {
            Name = "limit", Scope = ConfigurationScope.Match, Required = true,
            DataType = ConfigurationDataType.Integer,
            Validation = new ConfigurationValidation { Min = 2, Max = 8, Step = 2 }
        });
        await AddSettingAsync(new Configuration
        {
            Name = "optional", Scope = ConfigurationScope.Match, DataType = ConfigurationDataType.String
        });

        Assert.Equal(MatchError.InvalidSettings, (await CreateWithSettingsAsync()).Error);
        await using var context = _database.NewContext();
        var limit = await context.Configurations.FindAsync([setting.ConfigId], Cancellation);
        limit!.DefaultValue = "3";
        await context.SaveChangesAsync(Cancellation);
        Assert.Equal(MatchError.InvalidSettings, (await CreateWithSettingsAsync()).Error);
        limit.DefaultValue = "4";
        await context.SaveChangesAsync(Cancellation);

        var supplied = new MatchConfigurationRequest(setting.Id, "6");
        Assert.Equal(MatchError.InvalidSettings, (await CreateWithSettingsAsync(supplied with { Value = "9" })).Error);
        Assert.Equal(MatchError.InvalidSettings, (await CreateWithSettingsAsync(supplied, supplied)).Error);
        Assert.Equal(MatchError.InvalidSettings, (await CreateWithSettingsAsync(supplied with { GameConfigurationId = int.MaxValue })).Error);
        Assert.False(await context.Matches.AnyAsync(Cancellation));
        Assert.Empty(_notifications);

        var room = await CreateRoomAsync();
        Assert.Equal("4", Assert.Single(room.Configurations).Value);
        var custom = (await CreateWithSettingsAsync(supplied)).Response!;
        Assert.Equal("6", Assert.Single(custom.Configurations).Value);
        Assert.Equal(2, await context.MatchConfigurations.CountAsync(Cancellation));
    }

    [Fact]
    public async Task CreateMatch_UsesSelectedVersionForConfigurationAndNonConsecutiveSeats()
    {
        await using var catalog = _database.NewContext();
        var game = await catalog.Games.SingleAsync(Cancellation);
        game.GameModule = "test";
        game.Version = 7;
        game.EngineVersion = 2;
        game.MaxPlayers = 3;
        await catalog.SaveChangesAsync(Cancellation);
        var setting = await AddSettingAsync(new Configuration
        {
            Scope = ConfigurationScope.Match, Name = "mode",
            DataType = ConfigurationDataType.Boolean, DefaultValue = "true"
        });

        var rejected = await CreateWithSettingsAsync(new MatchConfigurationRequest(setting.Id, "false"));
        Assert.Equal(MatchError.InvalidSettings, rejected.Error);
        Assert.False(await catalog.Matches.AnyAsync(Cancellation));

        var room = (await CreateWithSettingsAsync()).Response!;
        Assert.Equal(7, room.GameVersion);
        Assert.Equal(2, room.EngineVersion);
        Assert.Equal(7, Assert.Single(room.Participants).Seat);
        game.EngineVersion = 1;
        await catalog.SaveChangesAsync(Cancellation);
        Assert.Equal(MatchError.SeatUnavailable, (await JoinRoomAsync(room.Id, _secondId, 1)).Error);
        var joined = (await JoinRoomAsync(room.Id, _secondId)).Response!;
        Assert.Equal(3, joined.Participants.Single(player => player.UserId == _secondId).Seat);
        Assert.Equal(MatchStatus.Started, (await JoinRoomAsync(room.Id, _thirdId, 5)).Response!.Status);

        var next = (await CreateWithSettingsAsync()).Response!;
        Assert.Equal(7, next.GameVersion);
        Assert.Equal(1, next.EngineVersion);
        Assert.Equal(1, Assert.Single(next.Participants).Seat);
    }

    [Fact]
    public async Task Select_WhenCatalogIsReplacedAndUnlinked_PreservesEffectiveValueAndLabels()
    {
        var setting = await AddSettingAsync(new Configuration
        {
            Name = "theme", DisplayName = "Tema", Scope = ConfigurationScope.Match, Order = 7,
            DataType = ConfigurationDataType.Select, Required = true,
            Options =
            [
                new ConfigurationOption { Name = "dark", DisplayName = "Oscuro" },
                new ConfigurationOption { Name = "light", DisplayName = "Claro" }
            ]
        });
        var dark = setting.Configuration.Options.Single(item => item.Name == "dark").Id.ToString();
        var light = setting.Configuration.Options.Single(item => item.Name == "light").Id.ToString();
        var invalid = await CreateWithSettingsAsync(new MatchConfigurationRequest(setting.Id, "dark"));
        Assert.Equal(MatchError.InvalidSettings, invalid.Error);

        await using (var context = _database.NewContext())
        {
            var definition = await context.Configurations.SingleAsync(Cancellation);
            definition.DefaultValue = dark;
            await context.SaveChangesAsync(Cancellation);
        }
        var room = await CreateRoomAsync();
        var original = Assert.Single(room.Configurations);
        Assert.Equal(dark, original.Value);
        Assert.Equal("dark", original.OptionName);
        Assert.Equal("Oscuro", original.OptionDisplayName);
        Assert.Equal("Tema", original.DisplayName);
        Assert.Equal(ConfigurationDataType.Select, original.DataType);
        Assert.Equal(7, original.Order);

        await using (var scope = _services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<ConfigurationService>();
            var replacement = new ReplaceConfigurationRequest(ConfigurationScope.Match, "style", "Estilo", null, true,
                5, light, ConfigurationDataType.Select, null, [new ConfigurationOptionRequest("light", "Luz", null, 1)]);
            var result = await service.Replace(setting.ConfigId, replacement);
            Assert.Equal(200, Assert.IsAssignableFrom<IStatusCodeHttpResult>(result).StatusCode);
        }
        var newer = Assert.Single((await CreateRoomAsync()).Configurations);
        Assert.Equal(light, newer.Value);
        Assert.Equal("Luz", newer.OptionDisplayName);
        Assert.Equal("style", newer.Name);

        await using (var scope = _services.CreateAsyncScope())
        {
            var links = scope.ServiceProvider.GetRequiredService<GameConfigurationService>();
            await links.Delete(setting.Id);
            var definitions = scope.ServiceProvider.GetRequiredService<ConfigurationService>();
            await definitions.Delete(setting.ConfigId);
        }

        Assert.Empty((await CreateRoomAsync()).Configurations);
        var started = (await JoinRoomAsync(room.Id, _secondId)).Response!;
        Assert.Equal(original, Assert.Single(started.Configurations));
        await using var verification = _services.CreateAsyncScope();
        var serviceForMatches = verification.ServiceProvider.GetRequiredService<MatchConfigurationService>();
        var stored = await serviceForMatches.GetMatchConfigurationAsync(original.Id, Cancellation);
        Assert.Equal("theme", stored!.ConfigurationName);
        Assert.Equal(dark, stored.Value);
        Assert.Equal("dark", stored.OptionName);
        Assert.Equal("Oscuro", stored.OptionDisplayName);
    }

    [Fact]
    public async Task CreateMatch_RejectsUserSettingsEvenWithALegacyLink()
    {
        await using var context = _database.NewContext();
        var definition = new Configuration { Name = "sound", Scope = ConfigurationScope.User, DefaultValue = "true" };
        context.Configurations.Add(definition);
        await context.SaveChangesAsync(Cancellation);
        await using var scope = _services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<GameConfigurationService>();
        var result = await service.Create(new CreateGameConfigurationRequest(_gameId, definition.Id));
        Assert.Equal(400, Assert.IsAssignableFrom<IStatusCodeHttpResult>(result).StatusCode);
        context.GameConfigurations.Add(new GameConfiguration { ConfigId = definition.Id, GameId = _gameId });
        await context.SaveChangesAsync(Cancellation);
        Assert.Equal(MatchError.InvalidSettings, (await CreateWithSettingsAsync()).Error);
    }

    [Fact]
    public async Task SeedAsync_WhenThemeWasUnlinked_DoesNotRestoreTheLink()
    {
        await using (var firstRun = _database.NewContext())
        {
            await new DatabaseSeeder(NullLogger<DatabaseSeeder>.Instance, firstRun).SeedAsync();
            var link = await firstRun.GameConfigurations.SingleAsync(Cancellation);
            firstRun.GameConfigurations.Remove(link);
            await firstRun.SaveChangesAsync(Cancellation);
        }

        await using var nextRun = _database.NewContext();
        await new DatabaseSeeder(NullLogger<DatabaseSeeder>.Instance, nextRun).SeedAsync();
        Assert.False(await nextRun.GameConfigurations.AnyAsync(Cancellation));
    }

    [Fact]
    public async Task FreezeMatchSettings_MigratesExistingGameAndSelectedOption()
    {
        var setting = await AddSettingAsync(new Configuration
        {
            Name = "theme", Scope = ConfigurationScope.Match, DataType = ConfigurationDataType.Select,
            Options = [new ConfigurationOption { Name = "dark", DisplayName = "Oscuro" }]
        });
        var optionId = setting.Configuration.Options.Single().Id.ToString();
        var room = (await CreateWithSettingsAsync(new MatchConfigurationRequest(setting.Id, optionId))).Response!;
        await using var context = _database.NewContext();
        await context.Database.MigrateAsync("RemoveMatchStartErrorCode", Cancellation);
        await context.Database.MigrateAsync(Cancellation);

        await using var scope = _services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<MatchService>();
        var restored = (await service.GetMatchAsync(room.Id, _ownerId, Cancellation)).Response!;
        Assert.Equal(room.GameModule, restored.GameModule);
        Assert.Equal(room.GameVersion, restored.GameVersion);
        Assert.Equal(room.EngineVersion, restored.EngineVersion);
        Assert.Equal(room.MinPlayers, restored.MinPlayers);
        Assert.Equal(room.MaxPlayers, restored.MaxPlayers);
        Assert.Equal(Assert.Single(room.Configurations), Assert.Single(restored.Configurations));
    }
}
