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
    public static bool IsValidRegex(string? pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
            return true;

        try
        {
            _ = new System.Text.RegularExpressions.Regex(pattern);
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
}
