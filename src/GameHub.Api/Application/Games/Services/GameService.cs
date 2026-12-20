namespace GameHub.Application.Games.Services;

using System.Security.Claims;
using GameHub.Application.Common.Extensions;
using GameHub.Application.Common.Models;
using GameHub.Application.Games.DTOs;
using GameHub.Application.Games.Queries;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using GameHub.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

public class GameService(AppDbContext context)
{
    private readonly AppDbContext _context = context;

    /// <summary>
    /// Listado paginado. 
    /// Orden de aplicación: seguridad/visibilidad → filtros → búsqueda → orden → conteo → paginado → includes → mapeo.
    /// </summary>
    public async Task<IResult> Index(PageRequest page, GameFilter filter, ClaimsPrincipal principal, CancellationToken ct = default)
    {
        IQueryable<Game> query = _context.Games.AsNoTracking();

        // La restricción de visibilidad va primero y no depende de los filtros del cliente
        if (!principal.IsAdmin())
            query = query.Where(g => !g.Hidden);

        query = query.ApplyFilter(filter).ApplySearch(page.Search);

        if (!query.TryApplySort(page.Sort, GameQuery.Sort, out var ordered, out var error))
            return Results.BadRequest(new { error });

        var result = await ordered
            .Include(g => g.Configurations)
                .ThenInclude(gc => gc.Configuration)
                    .ThenInclude(c => c.Options)
            .AsSplitQuery()
            .ToPagedAsync(page.Page, page.PageSize, ct);

        return Results.Ok(result.Map(ToResponse));
    }

    public async Task<IResult> Show(int gameId, ClaimsPrincipal principal)
    {
        var game = await Query()
            .AsNoTracking()
            .FirstOrDefaultAsync(g => g.Id == gameId);

        if (game is null)
            return Results.NotFound();

        if (game.Hidden && !principal.IsAdmin())
            return Results.NotFound();

        return Results.Ok(ToResponse(game));
    }

    public async Task<IResult> Create(CreateGameRequest request)
    {
        var conflict = await ValidateUniqueness(request.Name, request.Version, request.Slug);
        if (conflict is not null)
            return Results.Conflict(conflict);

        var configurations = await GetConfigurations(request.ConfigurationIds);
        if (configurations is null)
            return Results.BadRequest(new { error = "Una o más configuraciones no existen o no son de partida." });

        var game = new Game
        {
            Name = request.Name,
            DisplayName = request.DisplayName,
            Slug = request.Slug,
            Description = request.Description,
            Instructions = request.Instructions,
            MinPlayers = request.MinPlayers,
            MaxPlayers = request.MaxPlayers,
            MaxDuration = request.MaxDuration,
            Version = request.Version,
            EngineVersion = request.EngineVersion,
            GameModule = request.GameModule,
            HostingMode = request.HostingMode,
            ExternalEndpoint = request.ExternalEndpoint,
            Hidden = request.Hidden,
            Configurations = configurations.Select(c => new GameConfiguration { ConfigId = c.Id }).ToList()
        };

        _context.Games.Add(game);
        await _context.SaveChangesAsync();

        await _context.Entry(game).Collection(g => g.Configurations).Query()
            .Include(gc => gc.Configuration)
            .ThenInclude(c => c.Options)
            .LoadAsync();

        return Results.Created($"/api/games/{game.Id}", ToResponse(game));
    }

    public async Task<IResult> Replace(int gameId, ReplaceGameRequest request)
    {
        var game = await Query().FirstOrDefaultAsync(g => g.Id == gameId);
        if (game is null)
            return Results.NotFound();

        var conflict = await ValidateUniqueness(request.Name, request.Version, request.Slug, gameId);
        if (conflict is not null)
            return Results.Conflict(conflict);

        var configurations = await GetConfigurations(request.ConfigurationIds);
        if (configurations is null)
            return Results.BadRequest(new { error = "Una o más configuraciones no existen o no son de partida." });

        game.Name = request.Name;
        game.DisplayName = request.DisplayName;
        game.Slug = request.Slug;
        game.Description = request.Description;
        game.Instructions = request.Instructions;
        game.MinPlayers = request.MinPlayers;
        game.MaxPlayers = request.MaxPlayers;
        game.MaxDuration = request.MaxDuration;
        game.Version = request.Version;
        game.EngineVersion = request.EngineVersion;
        game.GameModule = request.GameModule;
        game.HostingMode = request.HostingMode;
        game.ExternalEndpoint = request.ExternalEndpoint;
        game.Hidden = request.Hidden;

        var nextIds = configurations.Select(configuration => configuration.Id).ToHashSet();
        foreach (var setting in game.Configurations.ToList())
        {
            if (!nextIds.Remove(setting.ConfigId))
                game.Configurations.Remove(setting);
        }

        foreach (var configId in nextIds)
            game.Configurations.Add(new GameConfiguration { GameId = game.Id, ConfigId = configId });

        await _context.SaveChangesAsync();
        return Results.Ok(ToResponse(game));
    }

    public async Task<IResult> Update(int gameId, UpdateGameRequest request)
    {
        var game = await Query().FirstOrDefaultAsync(g => g.Id == gameId);
        if (game is null)
            return Results.NotFound();

        var nextName = request.Name ?? game.Name;
        var nextVersion = request.Version ?? game.Version;
        var nextSlug = request.Slug ?? game.Slug;

        var conflict = await ValidateUniqueness(nextName, nextVersion, nextSlug, gameId);
        if (conflict is not null)
            return Results.Conflict(conflict);

        if (request.Name is not null) game.Name = request.Name;
        if (request.DisplayName is not null) game.DisplayName = request.DisplayName;
        if (request.Slug is not null) game.Slug = request.Slug;
        if (request.Description is not null) game.Description = request.Description;
        if (request.Instructions is not null) game.Instructions = request.Instructions;
        if (request.MinPlayers.HasValue) game.MinPlayers = request.MinPlayers.Value;
        if (request.MaxPlayers.HasValue) game.MaxPlayers = request.MaxPlayers;
        if (request.MaxDuration.HasValue) game.MaxDuration = request.MaxDuration;
        if (request.Version.HasValue) game.Version = request.Version.Value;
        if (request.EngineVersion.HasValue) game.EngineVersion = request.EngineVersion.Value;
        if (request.GameModule is not null) game.GameModule = request.GameModule;
        if (request.HostingMode.HasValue) game.HostingMode = request.HostingMode.Value;
        if (request.ExternalEndpoint is not null) game.ExternalEndpoint = request.ExternalEndpoint;
        if (request.Hidden.HasValue) game.Hidden = request.Hidden.Value;

        if (game.MaxPlayers is not null && game.MaxPlayers < game.MinPlayers)
            return Results.BadRequest(new { error = "MaxPlayers no puede ser menor que MinPlayers." });

        if (game.HostingMode == GameHostingMode.ExternalService && string.IsNullOrWhiteSpace(game.ExternalEndpoint))
            return Results.BadRequest(new { error = "ExternalEndpoint es requerido para juegos ExternalService." });

        if (game.HostingMode == GameHostingMode.InProcess)
            game.ExternalEndpoint = null;

        await _context.SaveChangesAsync();
        return Results.Ok(ToResponse(game));
    }

    public async Task<IResult> Delete(int gameId)
    {
        var game = await _context.Games.FindAsync(gameId);
        if (game is null)
            return Results.NotFound();

        _context.Games.Remove(game);
        await _context.SaveChangesAsync();
        return Results.NoContent();
    }

    private IQueryable<Game> Query()
        => _context.Games
            .Include(g => g.Configurations)
                .ThenInclude(gc => gc.Configuration)
                    .ThenInclude(c => c.Options);

    private async Task<string?> ValidateUniqueness(string name, int version, string slug, int? excludedId = null)
    {
        var duplicateNameVersion = await _context.Games.AnyAsync(g =>
            g.Name == name &&
            g.Version == version &&
            (excludedId == null || g.Id != excludedId.Value));

        if (duplicateNameVersion)
            return "Ya existe un juego con ese nombre y versión.";

        var duplicateSlug = await _context.Games.AnyAsync(g =>
            g.Slug == slug &&
            (excludedId == null || g.Id != excludedId.Value));

        return duplicateSlug ? "Ya existe un juego con ese slug." : null;
    }

    private async Task<List<Configuration>?> GetConfigurations(IReadOnlyCollection<int>? ids)
    {
        if (ids is null || ids.Count == 0)
            return [];

        var configurations = await _context.Configurations
            .Include(configuration => configuration.Options)
            .Where(c => ids.Contains(c.Id) && c.Scope == ConfigurationScope.Match)
            .ToListAsync();

        return configurations.Count == ids.Count ? configurations : null;
    }

    private static GameResponse ToResponse(Game game)
        => new(
            game.Id,
            game.Name,
            game.DisplayName,
            game.Slug,
            game.Description,
            game.Instructions,
            game.MinPlayers,
            game.MaxPlayers,
            game.MaxDuration,
            game.Version,
            game.EngineVersion,
            game.GameModule,
            game.HostingMode,
            game.ExternalEndpoint,
            game.Hidden,
            game.CreatedAt,
            game.Configurations
                .OrderBy(gc => gc.Configuration.Order)
                .ThenBy(gc => gc.Configuration.Name)
                .Select(gc => new GameConfigurationResponse(
                    gc.Id,
                    gc.ConfigId,
                    gc.Configuration.Name,
                    gc.Configuration.DisplayName,
                    gc.Configuration.Description,
                    gc.Configuration.Required,
                    gc.Configuration.DefaultValue,
                    gc.Configuration.DataType,
                    gc.Configuration.Options
                        .OrderBy(o => o.Order)
                        .ThenBy(o => o.Name)
                        .Select(o => new ConfigurationOptionResponse(
                            o.Id,
                            o.Name,
                            o.DisplayName,
                            o.Description))
                        .ToList()))
                .ToList());
}
