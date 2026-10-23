using FluentValidation;

namespace GameHub.Application.Users.Validators;

public class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        RuleFor(x => x.Nickname)
            .Must(nickname => nickname is null || nickname.Trim().Length > 0)
            .When(x => x.Nickname != null)
            .WithMessage("Nickname cannot be empty when provided.")
            .MaximumLength(50)
            .When(x => x.Nickname != null)
            .WithMessage("Nickname cannot be longer than 50 characters.");

        RuleFor(x => x.Email)
            .EmailAddress()
            .When(x => !string.IsNullOrWhiteSpace(x.Email))
            .WithMessage("Email is not valid.");
    }
}