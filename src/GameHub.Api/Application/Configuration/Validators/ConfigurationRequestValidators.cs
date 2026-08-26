namespace GameHub.Application.Configuration.Validators;

using GameHub.Domain.Enums;
using FluentValidation;
using GameHub.Application.Configuration.DTOs;

public class CreateConfigurationRequestValidator : AbstractValidator<CreateConfigurationRequest>
{
    public CreateConfigurationRequestValidator()
    {
        RuleFor(x => x.Scope).IsInEnum();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.Order).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DataType).IsInEnum();
        RuleFor(x => x.Validation).SetValidator(new ConfigurationValidationRequestValidator()!).When(x => x.Validation is not null);
        RuleForEach(x => x.Options).SetValidator(new ConfigurationOptionRequestValidator());
        RuleFor(x => x.Options)
            .Must(ConfigurationRequestValidation.HasUniqueOptionNames)
            .WithMessage("Las opciones no pueden repetir Name.")
            .When(x => x.Options is not null);

        RuleFor(x => x)
            .Must(x => x.DataType != ConfigurationDataType.Select || (x.Options?.Count > 0))
            .WithMessage("Las configuraciones Select deben tener al menos una opción.");

        RuleFor(x => x)
            .Must(x => x.DataType == ConfigurationDataType.Select || x.Options is null || x.Options.Count == 0)
            .WithMessage("Las opciones solo aplican a configuraciones Select.");

        RuleFor(x => x)
            .Must(x => ConfigurationRequestValidation.DefaultValueMatchesType(x.DataType, x.DefaultValue, x.Validation))
            .WithMessage("DefaultValue no es válido para el tipo de configuración.");
    }
}

public class ReplaceConfigurationRequestValidator : AbstractValidator<ReplaceConfigurationRequest>
{
    public ReplaceConfigurationRequestValidator()
    {
        RuleFor(x => x.Scope).IsInEnum();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.Order).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DataType).IsInEnum();
        RuleFor(x => x.Validation).SetValidator(new ConfigurationValidationRequestValidator()!).When(x => x.Validation is not null);
        RuleForEach(x => x.Options).SetValidator(new ConfigurationOptionRequestValidator());
        RuleFor(x => x.Options)
            .Must(ConfigurationRequestValidation.HasUniqueOptionNames)
            .WithMessage("Las opciones no pueden repetir Name.")
            .When(x => x.Options is not null);

        RuleFor(x => x)
            .Must(x => x.DataType != ConfigurationDataType.Select || (x.Options?.Count > 0))
            .WithMessage("Las configuraciones Select deben tener al menos una opción.");

        RuleFor(x => x)
            .Must(x => x.DataType == ConfigurationDataType.Select || x.Options is null || x.Options.Count == 0)
            .WithMessage("Las opciones solo aplican a configuraciones Select.");

        RuleFor(x => x)
            .Must(x => ConfigurationRequestValidation.DefaultValueMatchesType(x.DataType, x.DefaultValue, x.Validation))
            .WithMessage("DefaultValue no es válido para el tipo de configuración.");
    }
}

public class UpdateConfigurationRequestValidator : AbstractValidator<UpdateConfigurationRequest>
{
    public UpdateConfigurationRequestValidator()
    {
        RuleFor(x => x.Scope)
            .Must(x => x is null || Enum.IsDefined(x.Value))
            .WithMessage("Scope no es válido.");
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100).When(x => x.Name is not null);
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(160).When(x => x.DisplayName is not null);
        RuleFor(x => x.Description).MaximumLength(500).When(x => x.Description is not null);
        RuleFor(x => x.Order)
            .Must(x => x is null || x >= 0)
            .WithMessage("Order debe ser mayor o igual a 0.");
        RuleFor(x => x.DataType)
            .Must(x => x is null || Enum.IsDefined(x.Value))
            .WithMessage("DataType no es válido.");
        RuleFor(x => x.Validation).SetValidator(new ConfigurationValidationRequestValidator()!).When(x => x.Validation is not null);

        RuleFor(x => x)
            .Must(x =>
                x.Scope.HasValue ||
                x.Name is not null ||
                x.DisplayName is not null ||
                x.Description is not null ||
                x.Required.HasValue ||
                x.Order.HasValue ||
                x.DefaultValue is not null ||
                x.DataType.HasValue ||
                x.Validation is not null)
            .WithMessage("Debe enviar al menos un campo para actualizar.");
    }
}

public class ConfigurationValidationRequestValidator : AbstractValidator<ConfigurationValidationRequest>
{
    public ConfigurationValidationRequestValidator()
    {
        RuleFor(x => x.Step).GreaterThan(0).When(x => x.Step.HasValue);
        RuleFor(x => x.MinLength).GreaterThanOrEqualTo(0).When(x => x.MinLength.HasValue);
        RuleFor(x => x.MaxLength).GreaterThanOrEqualTo(0).When(x => x.MaxLength.HasValue);

        RuleFor(x => x)
            .Must(x => x.Min is null || x.Max is null || x.Min <= x.Max)
            .WithMessage("Min no puede ser mayor que Max.");

        RuleFor(x => x)
            .Must(x => x.MinLength is null || x.MaxLength is null || x.MinLength <= x.MaxLength)
            .WithMessage("MinLength no puede ser mayor que MaxLength.");

        RuleFor(x => x.Regex)
            .Must(ConfigurationRequestValidation.IsValidRegex)
            .WithMessage("Regex no tiene un formato válido.")
            .When(x => !string.IsNullOrWhiteSpace(x.Regex));
    }
}

public class ConfigurationOptionRequestValidator : AbstractValidator<ConfigurationOptionRequest>
{
    public ConfigurationOptionRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.Order).GreaterThanOrEqualTo(0);
    }
}

public static class ConfigurationRequestValidation
{
    public static bool DefaultValueMatchesType(
        ConfigurationDataType dataType,
        string? defaultValue,
        ConfigurationValidationRequest? validation)
    {
        if (string.IsNullOrEmpty(defaultValue))
            return true;

        return dataType switch
        {
            ConfigurationDataType.Boolean => bool.TryParse(defaultValue, out _),
            ConfigurationDataType.Integer => IntegerDefaultIsValid(defaultValue, validation),
            ConfigurationDataType.String => StringDefaultIsValid(defaultValue, validation),
            ConfigurationDataType.Select => true,
            _ => false
        };
    }

    public static bool IsValidRegex(string? pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
            return true;

        try
        {
            _ = System.Text.RegularExpressions.Regex.Match("", pattern);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    public static bool HasUniqueOptionNames(IReadOnlyCollection<ConfigurationOptionRequest>? options)
    {
        if (options is null)
            return true;

        return options
            .Select(o => o.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count() == options.Count;
    }

    private static bool IntegerDefaultIsValid(string defaultValue, ConfigurationValidationRequest? validation)
    {
        if (!int.TryParse(defaultValue, out var value))
            return false;

        if (validation?.Min is not null && value < validation.Min)
            return false;

        if (validation?.Max is not null && value > validation.Max)
            return false;

        if (validation?.Step is > 0)
        {
            var baseline = validation.Min ?? 0;
            return (value - baseline) % validation.Step.Value == 0;
        }

        return true;
    }

    private static bool StringDefaultIsValid(string defaultValue, ConfigurationValidationRequest? validation)
    {
        if (validation?.MinLength is not null && defaultValue.Length < validation.MinLength)
            return false;

        if (validation?.MaxLength is not null && defaultValue.Length > validation.MaxLength)
            return false;

        return string.IsNullOrEmpty(validation?.Regex) ||
            System.Text.RegularExpressions.Regex.IsMatch(defaultValue, validation.Regex);
    }
}
