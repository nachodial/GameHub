namespace GameHub.Application.Configuration.Services;

using GameHub.Application.Configuration.Validators;
using GameHub.Domain.Entities;
using GameHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

public class ConfigurationValueService
{
    private readonly AppDbContext _context;
    private readonly ConfigurationValueValidatorFactory _validatorFactory;

    public ConfigurationValueService(AppDbContext context, ConfigurationValueValidatorFactory validatorFactory)
    {
        _context = context;
        _validatorFactory = validatorFactory;
    }

    public async Task<IResult> SetUserConfigurationValueAsync(int userId, int configId, string rawValue)
    {
        var configuration = await _context.Configurations
            .Include(c => c.Options)   // necesario para el validador Select
            .FirstOrDefaultAsync(c => c.Id == configId);

        if (configuration is null)
            return Results.NotFound();

        var validator = _validatorFactory.Get(configuration.DataType);
        if (!validator.IsValid(configuration, rawValue, out var error))
            return Results.BadRequest(new { error });

        var existing = await _context.UserConfigurationValues
            .FirstOrDefaultAsync(v => v.UserId == userId && v.ConfigId == configId);

        if (existing is null)
            _context.UserConfigurationValues.Add(new UserConfigurationValues { UserId = userId, ConfigId = configId, Value = rawValue });
        else
            existing.Value = rawValue;

        await _context.SaveChangesAsync();
        return Results.Ok();
    }
}
