namespace GameHub.Application.Matches.Validators;

using FluentValidation;
using GameHub.Application.Matches.DTOs;
using GameHub.Domain.Enums;

public class CreateCustomMatchRequestValidator : AbstractValidator<CreateCustomMatchRequest>
{
    public CreateCustomMatchRequestValidator()
    {
        RuleFor(request => request.GameId).GreaterThan(0);
        RuleFor(request => request.Visibility).Must(visibility => visibility is MatchVisibility.Public or MatchVisibility.Private);
        RuleFor(request => request.Password).NotEmpty()
            .When(request => request.Visibility == MatchVisibility.Private)
            .WithMessage("La contraseña es obligatoria para partidas privadas.");
        RuleFor(request => request.Password).MaximumLength(100).When(request => request.Password is not null);
        RuleFor(request => request.Seat).GreaterThan(0).When(request => request.Seat.HasValue);
        RuleFor(request => request.Configurations).Must(HasUniqueConfigurations).WithMessage("No puede haber configuraciones repetidas.");
        RuleForEach(request => request.Configurations).SetValidator(new MatchConfigurationRequestValidator());
    }

    private static bool HasUniqueConfigurations(IReadOnlyCollection<MatchConfigurationRequest>? configurations)
        => configurations is null || configurations.Select(setting => setting.GameConfigurationId).Distinct().Count() == configurations.Count;
}

public class JoinMatchRequestValidator : AbstractValidator<JoinMatchRequest>
{
    public JoinMatchRequestValidator()
    {
        RuleFor(request => request.Type).Equal(ParticipantType.Player);
        RuleFor(request => request.Password).MaximumLength(100);
        RuleFor(request => request.Seat).GreaterThan(0).When(request => request.Seat.HasValue);
    }
}

public class MatchConfigurationRequestValidator : AbstractValidator<MatchConfigurationRequest>
{
    public MatchConfigurationRequestValidator()
    {
        RuleFor(request => request.GameConfigurationId).GreaterThan(0);
        RuleFor(request => request.Value).NotEmpty();
    }
}
