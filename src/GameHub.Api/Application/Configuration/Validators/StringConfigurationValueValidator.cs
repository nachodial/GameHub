namespace GameHub.Application.Configuration.Validators;

using System.Text.RegularExpressions;
using GameHub.Domain.Enums;
using GameHub.Domain.Entities;

public class StringConfigurationValueValidator : IConfigurationValueValidator
{
    public ConfigurationDataType DataType => ConfigurationDataType.String;

    public bool IsValid(Configuration configuration, string rawValue, out string? error)
    {
        var rules = configuration.Validation;
        if (rules?.MinLength is not null && rawValue.Length < rules.MinLength)
        {
            error = $"Debe tener al menos {rules.MinLength} caracteres.";
            return false;
        }
        if (rules?.MaxLength is not null && rawValue.Length > rules.MaxLength)
        {
            error = $"No puede superar {rules.MaxLength} caracteres.";
            return false;
        }
        if (!string.IsNullOrEmpty(rules?.Regex))
        {
            try
            {
                if (!Regex.IsMatch(rawValue, rules.Regex, RegexOptions.None, TimeSpan.FromMilliseconds(100)))
                {
                    error = "El valor no cumple el formato esperado.";
                    return false;
                }
            }
            catch (Exception exception) when (exception is ArgumentException or RegexMatchTimeoutException)
            {
                error = "No se pudo validar el formato de la configuración.";
                return false;
            }
        }

        error = null;
        return true;
    }
}
