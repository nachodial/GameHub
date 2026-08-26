namespace GameHub.Application.Participants.Validators;

using FluentValidation;
using GameHub.Application.Participants.DTOs;
using GameHub.Domain.Enums;

public class CreateParticipantRequestValidator : AbstractValidator<CreateParticipantRequest>
{
    public CreateParticipantRequestValidator()
    {
        RuleFor(x => x.MatchId).GreaterThan(0);
        RuleFor(x => x.UserId).GreaterThan(0);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Seat).NotNull().When(x => x.Type == ParticipantType.Player);
        RuleFor(x => x.Seat).Null().When(x => x.Type == ParticipantType.Spectator);
    }
}

public class ReplaceParticipantRequestValidator : AbstractValidator<ReplaceParticipantRequest>
{
    public ReplaceParticipantRequestValidator()
    {
        RuleFor(x => x.MatchId).GreaterThan(0);
        RuleFor(x => x.UserId).GreaterThan(0);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Seat).NotNull().When(x => x.Type == ParticipantType.Player);
        RuleFor(x => x.Seat).Null().When(x => x.Type == ParticipantType.Spectator);
    }
}

public class UpdateParticipantRequestValidator : AbstractValidator<UpdateParticipantRequest>
{
    public UpdateParticipantRequestValidator()
    {
        RuleFor(x => x.MatchId).GreaterThan(0).When(x => x.MatchId.HasValue);
        RuleFor(x => x.UserId).GreaterThan(0).When(x => x.UserId.HasValue);
        RuleFor(x => x.Type).Must(x => x is null || Enum.IsDefined(x.Value)).WithMessage("Type no es válido.");
        RuleFor(x => x).Must(x => x.MatchId.HasValue || x.UserId.HasValue || x.Seat.HasValue || x.Type.HasValue).WithMessage("Debe enviar al menos un campo para actualizar.");
    }
}
