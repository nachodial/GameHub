namespace GameHub.Application.Configuration.Validators;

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
        if (!string.IsNullOrEmpty(rules?.Regex) && !System.Text.RegularExpressions.Regex.IsMatch(rawValue, rules.Regex))
        {
            error = "El valor no cumple el formato esperado.";
            return false;
        }

        error = null;
        return true;
    }
}
