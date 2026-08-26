namespace GameHub.Application.GameConfigurations.Validators;

using FluentValidation;
using GameHub.Application.GameConfigurations.DTOs;

public class CreateGameConfigurationRequestValidator : AbstractValidator<CreateGameConfigurationRequest>
{
    public CreateGameConfigurationRequestValidator()
    {
        RuleFor(x => x.GameId).GreaterThan(0);
        RuleFor(x => x.ConfigId).GreaterThan(0);
    }
}

public class ReplaceGameConfigurationRequestValidator : AbstractValidator<ReplaceGameConfigurationRequest>
{
    public ReplaceGameConfigurationRequestValidator()
    {
        RuleFor(x => x.GameId).GreaterThan(0);
        RuleFor(x => x.ConfigId).GreaterThan(0);
    }
}

public class UpdateGameConfigurationRequestValidator : AbstractValidator<UpdateGameConfigurationRequest>
{
    public UpdateGameConfigurationRequestValidator()
    {
        RuleFor(x => x.GameId).GreaterThan(0).When(x => x.GameId.HasValue);
        RuleFor(x => x.ConfigId).GreaterThan(0).When(x => x.ConfigId.HasValue);
        RuleFor(x => x).Must(x => x.GameId.HasValue || x.ConfigId.HasValue).WithMessage("Debe enviar al menos un campo para actualizar.");
    }
}
