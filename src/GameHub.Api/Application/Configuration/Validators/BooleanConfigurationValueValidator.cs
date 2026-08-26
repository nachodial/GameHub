namespace GameHub.Application.Configuration.Validators;

using GameHub.Domain.Enums;
using Domain.Entities;

public class BooleanConfigurationValueValidator : IConfigurationValueValidator
{
    public ConfigurationDataType DataType => ConfigurationDataType.Boolean;

    public bool IsValid(Configuration configuration, string rawValue, out string? error)
    {
        if (!bool.TryParse(rawValue, out _))
        {
            error = "El valor debe ser 'true' o 'false'.";
            return false;
        }
        error = null;
        return true;
    }
}
