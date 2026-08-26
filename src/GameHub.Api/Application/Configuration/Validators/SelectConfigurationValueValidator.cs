namespace GameHub.Application.Configuration.Validators;

using GameHub.Domain.Enums;
using GameHub.Domain.Entities;

public class SelectConfigurationValueValidator : IConfigurationValueValidator
{
    public ConfigurationDataType DataType => ConfigurationDataType.Select;

    public bool IsValid(Configuration configuration, string rawValue, out string? error)
    {
        if (configuration.Options.Count <= 0)
        {
            error = "La configuración no tiene opciones.";
            return false;
        }

        var validValues = configuration.Options.Select(o => o.Id.ToString());
        if (!validValues.Contains(rawValue))
        {
            error = "El valor seleccionado no es una opción válida.";
            return false;
        }
        error = null;
        return true;
    }
}
