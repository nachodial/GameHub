using Api.Enums;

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