namespace GameHub.Application.Configuration.Services;

using GameHub.Domain.Enums;
using GameHub.Domain.Entities;
using GameHub.Application.Common.Models;
using GameHub.Application.Configuration.DTOs;
using GameHub.Application.Configuration.Queries;
using GameHub.Application.Configuration.Validators;
using GameHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using GameHub.Application.Common.Extensions;

public class ConfigurationService(AppDbContext context, ConfigurationValueValidatorFactory validatorFactory)
{
    private readonly AppDbContext _context = context;
    private readonly ConfigurationValueValidatorFactory _validatorFactory = validatorFactory;

    /// <summary>
    /// Listado paginado. Orden de aplicación: filtros → búsqueda → orden
    /// → conteo → paginado → includes → mapeo.
    /// </summary>
    public async Task<IResult> Index(PageRequest page, ConfigurationFilter filter, CancellationToken ct = default)
    {
        var query = _context.Configurations
            .AsNoTracking()
            .ApplyFilter(filter)
            .ApplySearch(page.Search);

        if (!query.TryApplySort(page.Sort, ConfigurationQuery.Sort, out var ordered, out var error))
            return Results.BadRequest(new { error });

        var result = await ordered
            .Include(c => c.Options)
            .AsSplitQuery()
            .ToPagedAsync(page.Page, page.PageSize, ct);

        return Results.Ok(result.Map(ToResponse));
    }

    public async Task<IResult> Show(int configId)
    {
        var configuration = await _context.Configurations
            .AsNoTracking()
            .Include(c => c.Options)
            .FirstOrDefaultAsync(c => c.Id == configId);

        return configuration is null
            ? Results.NotFound()
            : Results.Ok(ToResponse(configuration));
    }

    public async Task<IResult> Create(CreateConfigurationRequest request)
    {
        if (await NameExistsAsync(request.Scope, request.Name))
            return Results.Conflict("Ya existe una configuración con ese nombre para el scope indicado.");

        var configuration = new Configuration
        {
            Scope = request.Scope,
            Name = request.Name,
            DisplayName = request.DisplayName,
            Description = request.Description,
            Required = request.Required,
            Order = request.Order,
            DefaultValue = request.DefaultValue,
            DataType = request.DataType,
            Validation = ToValidation(request.Validation),
            Options = ToOptions(request.Options)
        };

        if (!IsValidConfigurationState(configuration, out var error))
            return Results.BadRequest(new { error });

        _context.Configurations.Add(configuration);
        await _context.SaveChangesAsync();

        return Results.Created($"/api/configurations/{configuration.Id}", ToResponse(configuration));
    }

    public async Task<IResult> Update(int configId, UpdateConfigurationRequest request)
    {
        var configuration = await _context.Configurations
            .Include(c => c.Options)
            .FirstOrDefaultAsync(c => c.Id == configId);

        if (configuration is null)
            return Results.NotFound();

        var nextScope = request.Scope ?? configuration.Scope;
        var nextName = request.Name ?? configuration.Name;

        if (await NameExistsAsync(nextScope, nextName, configId))
            return Results.Conflict("Ya existe una configuración con ese nombre para el scope indicado.");

        if (await HasIncompatibleScopeAsync(configId, nextScope))
            return Results.Conflict("La configuración está asociada a un juego y debe conservar el ámbito de partida.");

        if (request.Scope.HasValue)
            configuration.Scope = request.Scope.Value;
        if (request.Name is not null)
            configuration.Name = request.Name;
        if (request.DisplayName is not null)
            configuration.DisplayName = request.DisplayName;
        if (request.Description is not null)
            configuration.Description = request.Description;
        if (request.Required.HasValue)
            configuration.Required = request.Required.Value;
        if (request.Order.HasValue)
            configuration.Order = request.Order.Value;
        if (request.DefaultValue is not null)
            configuration.DefaultValue = request.DefaultValue;
        if (request.DataType.HasValue)
            configuration.DataType = request.DataType.Value;
        if (request.Validation is not null)
            configuration.Validation = ToValidation(request.Validation);

        if (!IsValidConfigurationState(configuration, out var error))
            return Results.BadRequest(new { error });

        await _context.SaveChangesAsync();
        return Results.Ok(ToResponse(configuration));
    }

    public async Task<IResult> Replace(int configId, ReplaceConfigurationRequest request)
    {
        var configuration = await _context.Configurations
            .Include(c => c.Options)
            .FirstOrDefaultAsync(c => c.Id == configId);

        if (configuration is null)
            return Results.NotFound();

        if (await NameExistsAsync(request.Scope, request.Name, configId))
            return Results.Conflict("Ya existe una configuración con ese nombre para el scope indicado.");

        if (await HasIncompatibleScopeAsync(configId, request.Scope))
            return Results.Conflict("La configuración está asociada a un juego y debe conservar el ámbito de partida.");

        configuration.Scope = request.Scope;
        configuration.Name = request.Name;
        configuration.DisplayName = request.DisplayName;
        configuration.Description = request.Description;
        configuration.Required = request.Required;
        configuration.Order = request.Order;
        configuration.DefaultValue = request.DefaultValue;
        configuration.DataType = request.DataType;
        configuration.Validation = ToValidation(request.Validation);

        ReplaceOptions(configuration, request.Options);

        if (!IsValidConfigurationState(configuration, out var error))
            return Results.BadRequest(new { error });

        await _context.SaveChangesAsync();
        return Results.Ok(ToResponse(configuration));
    }

    public async Task<IResult> Delete(int configId)
    {
        var configuration = await _context.Configurations.FindAsync(configId);

        if (configuration is null)
            return Results.NotFound();

        _context.Configurations.Remove(configuration);
        await _context.SaveChangesAsync();

        return Results.NoContent();
    }

    private async Task<bool> HasIncompatibleScopeAsync(int configId, ConfigurationScope scope)
        => scope != ConfigurationScope.Match && await _context.GameConfigurations.AnyAsync(setting => setting.ConfigId == configId);

    private Task<bool> NameExistsAsync(ConfigurationScope scope, string name, int? excludedId = null)
    {
        return _context.Configurations
            .AnyAsync(c =>
                c.Scope == scope &&
                c.Name == name &&
                (excludedId == null || c.Id != excludedId.Value));
    }

    private bool IsValidConfigurationState(Configuration configuration, out string? error)
    {
        if (configuration.DataType == ConfigurationDataType.Select && configuration.Options.Count == 0)
        {
            error = "Las configuraciones Select deben tener al menos una opción.";
            return false;
        }

        if (configuration.DataType != ConfigurationDataType.Select && configuration.Options.Count > 0)
        {
            error = "Las opciones solo aplican a configuraciones Select.";
            return false;
        }

        if (configuration.DefaultValue is not null)
        {
            if (string.IsNullOrWhiteSpace(configuration.DefaultValue))
            {
                error = "El valor predeterminado no puede estar vacío.";
                return false;
            }

            var validator = _validatorFactory.Get(configuration.DataType);
            return validator.IsValid(configuration, configuration.DefaultValue, out error);
        }

        error = null;
        return true;
    }

    private static void ReplaceOptions(Configuration configuration, IReadOnlyCollection<ConfigurationOptionRequest>? requests)
    {
        // Conservar el id de las opciones que mantienen su nombre técnico.
        var replacements = ToOptions(requests).ToDictionary(option => option.Name);
        foreach (var option in configuration.Options.ToList())
        {
            if (!replacements.Remove(option.Name, out var replacement))
            {
                configuration.Options.Remove(option);
                continue;
            }

            option.DisplayName = replacement.DisplayName;
            option.Description = replacement.Description;
            option.Order = replacement.Order;
        }

        foreach (var option in replacements.Values)
            configuration.Options.Add(option);
    }

    private static ConfigurationValidation? ToValidation(ConfigurationValidationRequest? request)
    {
        return request is null
            ? null
            : new ConfigurationValidation
            {
                Min = request.Min,
                Max = request.Max,
                Step = request.Step,
                Regex = request.Regex,
                MinLength = request.MinLength,
                MaxLength = request.MaxLength
            };
    }

    private static List<ConfigurationOption> ToOptions(IReadOnlyCollection<ConfigurationOptionRequest>? requests)
    {
        return requests?
            .Select(o => new ConfigurationOption
            {
                Name = o.Name,
                DisplayName = o.DisplayName,
                Description = o.Description,
                Order = o.Order
            })
            .ToList() ?? [];
    }

    private static ConfigurationResponse ToResponse(Configuration configuration)
    {
        return new ConfigurationResponse(
            configuration.Id,
            configuration.Scope,
            configuration.Name,
            configuration.DisplayName,
            configuration.Description,
            configuration.Required,
            configuration.Order,
            configuration.DefaultValue,
            configuration.DataType,
            configuration.Validation is null
                ? null
                : new ConfigurationValidationResponse(
                    configuration.Validation.Min,
                    configuration.Validation.Max,
                    configuration.Validation.Step,
                    configuration.Validation.Regex,
                    configuration.Validation.MinLength,
                    configuration.Validation.MaxLength),
            configuration.Options
                .OrderBy(o => o.Order)
                .ThenBy(o => o.Name)
                .Select(o => new ConfigurationOptionResponse(
                    o.Id,
                    o.Name,
                    o.DisplayName,
                    o.Description,
                    o.Order))
                .ToList());
    }
}
