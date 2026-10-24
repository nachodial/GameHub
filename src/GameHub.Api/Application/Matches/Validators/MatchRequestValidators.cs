namespace GameHub.Application.Matches.Validators;

using FluentValidation;
using GameHub.Application.Matches.DTOs;
using GameHub.Domain.Enums;

public class CreateMatchRequestValidator : AbstractValidator<CreateMatchRequest>
{
    public CreateMatchRequestValidator()
    {
        RuleFor(x => x.GameId).GreaterThan(0);
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Visibility).IsInEnum();
        RuleFor(x => x.JoinCode).NotEmpty().When(x => x.Visibility == MatchVisibility.Private);
        RuleFor(x => x.Participants).Must(HasUniqueUsers).WithMessage("No puede haber usuarios repetidos.");
        RuleFor(x => x.Participants).Must(HasUniquePlayerSeats).WithMessage("No puede haber seats repetidos.");
        RuleFor(x => x.Configurations).Must(HasUniqueConfigurations).WithMessage("No puede haber configuraciones repetidas.");
        RuleForEach(x => x.Participants).SetValidator(new ParticipantRequestValidator());
        RuleForEach(x => x.Configurations).SetValidator(new MatchConfigurationRequestValidator());
    }

    private static bool HasUniqueUsers(IReadOnlyCollection<ParticipantRequest>? participants)
        => participants is null || participants.Select(p => p.UserId).Distinct().Count() == participants.Count;

    private static bool HasUniquePlayerSeats(IReadOnlyCollection<ParticipantRequest>? participants)
        => participants is null ||
           participants.Where(p => p.Type == ParticipantType.Player && p.Seat.HasValue)
               .Select(p => p.Seat!.Value)
               .Distinct()
               .Count() == participants.Count(p => p.Type == ParticipantType.Player && p.Seat.HasValue);

    private static bool HasUniqueConfigurations(IReadOnlyCollection<MatchConfigurationRequest>? configurations)
        => configurations is null || configurations.Select(c => c.GameConfigurationId).Distinct().Count() == configurations.Count;
}

public class ReplaceMatchRequestValidator : AbstractValidator<ReplaceMatchRequest>
{
    public ReplaceMatchRequestValidator()
    {
        RuleFor(x => x.GameId).GreaterThan(0);
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Visibility).IsInEnum();
        RuleFor(x => x.JoinCode).NotEmpty().When(x => x.Visibility == MatchVisibility.Private);
        RuleFor(x => x.Participants).Must(HasUniqueUsers).WithMessage("No puede haber usuarios repetidos.");
        RuleFor(x => x.Participants).Must(HasUniquePlayerSeats).WithMessage("No puede haber seats repetidos.");
        RuleFor(x => x.Configurations).Must(HasUniqueConfigurations).WithMessage("No puede haber configuraciones repetidas.");
        RuleForEach(x => x.Participants).SetValidator(new ParticipantRequestValidator());
        RuleForEach(x => x.Configurations).SetValidator(new MatchConfigurationRequestValidator());
    }

    private static bool HasUniqueUsers(IReadOnlyCollection<ParticipantRequest>? participants)
        => participants is null || participants.Select(p => p.UserId).Distinct().Count() == participants.Count;

    private static bool HasUniquePlayerSeats(IReadOnlyCollection<ParticipantRequest>? participants)
        => participants is null ||
           participants.Where(p => p.Type == ParticipantType.Player && p.Seat.HasValue)
               .Select(p => p.Seat!.Value)
               .Distinct()
               .Count() == participants.Count(p => p.Type == ParticipantType.Player && p.Seat.HasValue);

    private static bool HasUniqueConfigurations(IReadOnlyCollection<MatchConfigurationRequest>? configurations)
        => configurations is null || configurations.Select(c => c.GameConfigurationId).Distinct().Count() == configurations.Count;
}

public class CreateCustomMatchRequestValidator : AbstractValidator<CreateCustomMatchRequest>
{
    public CreateCustomMatchRequestValidator()
    {
        RuleFor(x => x.GameId).GreaterThan(0);
        RuleFor(x => x.Visibility).IsInEnum();
        // El JoinCode lo genera el backend para cualquier partida custom.
        RuleFor(x => x.Password).NotEmpty()
            .When(x => x.Visibility == MatchVisibility.Private)
            .WithMessage("La contraseña es obligatoria para partidas privadas.");
        RuleFor(x => x.Password).MaximumLength(100).When(x => x.Password is not null);
        RuleFor(x => x.Seat).GreaterThan(0).When(x => x.Seat.HasValue);
        RuleFor(x => x.Configurations).Must(HasUniqueConfigurations).WithMessage("No puede haber configuraciones repetidas.");
        RuleForEach(x => x.Configurations).SetValidator(new MatchConfigurationRequestValidator());
    }

    private static bool HasUniqueConfigurations(IReadOnlyCollection<MatchConfigurationRequest>? configurations)
        => configurations is null || configurations.Select(c => c.GameConfigurationId).Distinct().Count() == configurations.Count;
}

public class JoinMatchRequestValidator : AbstractValidator<JoinMatchRequest>
{
    public JoinMatchRequestValidator()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Seat).GreaterThan(0).When(x => x.Seat.HasValue);
        RuleFor(x => x.Seat).Null().When(x => x.Type == ParticipantType.Spectator);
    }
}

public class UpdateMatchRequestValidator : AbstractValidator<UpdateMatchRequest>
{
    public UpdateMatchRequestValidator()
    {
        RuleFor(x => x.GameId).GreaterThan(0).When(x => x.GameId.HasValue);
        RuleFor(x => x.Status).Must(x => x is null || Enum.IsDefined(x.Value)).WithMessage("Status no es válido.");
        RuleFor(x => x.Visibility).Must(x => x is null || Enum.IsDefined(x.Value)).WithMessage("Visibility no es válido.");
        RuleFor(x => x.JoinCode).NotEmpty().When(x => x.Visibility == MatchVisibility.Private);
        RuleFor(x => x).Must(HasAnyField).WithMessage("Debe enviar al menos un campo para actualizar.");
    }

    private static bool HasAnyField(UpdateMatchRequest x)
        => x.GameId.HasValue ||
           x.OwnerUserId.HasValue ||
           x.Status.HasValue ||
           x.Visibility.HasValue ||
           x.JoinCode is not null ||
           x.Password is not null ||
           x.EndedAt.HasValue;
}

public class ParticipantRequestValidator : AbstractValidator<ParticipantRequest>
{
    public ParticipantRequestValidator()
    {
        RuleFor(x => x.UserId).GreaterThan(0);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Seat).NotNull().When(x => x.Type == ParticipantType.Player);
        RuleFor(x => x.Seat).Null().When(x => x.Type == ParticipantType.Spectator);
    }
}

public class MatchConfigurationRequestValidator : AbstractValidator<MatchConfigurationRequest>
{
    public MatchConfigurationRequestValidator()
    {
        RuleFor(x => x.GameConfigurationId).GreaterThan(0);
        RuleFor(x => x.Value).NotEmpty();
    }
}
