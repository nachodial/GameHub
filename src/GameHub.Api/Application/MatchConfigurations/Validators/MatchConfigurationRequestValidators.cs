namespace GameHub.Application.MatchConfigurations.Validators;

using FluentValidation;
using GameHub.Application.MatchConfigurations.DTOs;

public class CreateMatchConfigurationRequestValidator : AbstractValidator<CreateMatchConfigurationRequest>
{
    public CreateMatchConfigurationRequestValidator()
    {
        RuleFor(x => x.MatchId).GreaterThan(0);
        RuleFor(x => x.GameConfigurationId).GreaterThan(0);
        RuleFor(x => x.Value).NotEmpty();
    }
}

public class ReplaceMatchConfigurationRequestValidator : AbstractValidator<ReplaceMatchConfigurationRequest>
{
    public ReplaceMatchConfigurationRequestValidator()
    {
        RuleFor(x => x.MatchId).GreaterThan(0);
        RuleFor(x => x.GameConfigurationId).GreaterThan(0);
        RuleFor(x => x.Value).NotEmpty();
    }
}

public class UpdateMatchConfigurationRequestValidator : AbstractValidator<UpdateMatchConfigurationRequest>
{
    public UpdateMatchConfigurationRequestValidator()
    {
        RuleFor(x => x.MatchId).GreaterThan(0).When(x => x.MatchId.HasValue);
        RuleFor(x => x.GameConfigurationId).GreaterThan(0).When(x => x.GameConfigurationId.HasValue);
        RuleFor(x => x.Value).NotEmpty().When(x => x.Value is not null);
        RuleFor(x => x).Must(x => x.MatchId.HasValue || x.GameConfigurationId.HasValue || x.Value is not null).WithMessage("Debe enviar al menos un campo para actualizar.");
    }
}
