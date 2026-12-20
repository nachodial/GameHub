namespace GameHub.Application.Configuration.Validators;

using GameHub.Domain.Enums;
using Domain.Entities;

public class IntegerConfigurationValueValidator : IConfigurationValueValidator
{
    public ConfigurationDataType DataType => ConfigurationDataType.Integer;

    public bool IsValid(Configuration configuration, string rawValue, out string? error)
    {
        if (!int.TryParse(rawValue, out var value))
        {
            error = "El valor debe ser un número entero.";
            return false;
        }

        var rules = configuration.Validation;
        if (rules?.Min is not null && value < rules.Min)
        {
            error = $"El valor debe ser mayor o igual a {rules.Min}.";
            return false;
        }
        if (rules?.Max is not null && value > rules.Max)
        {
            error = $"El valor debe ser menor o igual a {rules.Max}.";
            return false;
        }
        if (rules?.Step is > 0)
        {
            var baseline = rules.Min ?? 0;
            if (((long)value - baseline) % rules.Step.Value != 0)
            {
                error = $"El valor debe incrementarse de a {rules.Step}.";
                return false;
            }
        }

        error = null;
        return true;
    }
}
