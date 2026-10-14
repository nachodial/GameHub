namespace GameHub.Application.Auth.Validators;

using FluentValidation;
using GameHub.Application.Auth.DTOs;

public class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty()
            .EmailAddress();

        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(8)
            .Matches("[A-Z]").WithMessage("Debe tener al menos una mayúscula")
            .Matches("[0-9]").WithMessage("Debe tener al menos un número");

        RuleFor(x => x.Nickname)
            .NotEmpty()
            .MaximumLength(64);
    }
}