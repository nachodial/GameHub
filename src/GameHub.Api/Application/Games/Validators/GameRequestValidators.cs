namespace GameHub.Application.Games.Validators;

using FluentValidation;
using GameHub.Application.Games.DTOs;
using GameHub.Domain.Enums;

public class CreateGameRequestValidator : AbstractValidator<CreateGameRequest>
{
    public CreateGameRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Slug).NotEmpty().MaximumLength(150);
        RuleFor(x => x.GameModule).NotEmpty().MaximumLength(100);
        RuleFor(x => x.MinPlayers).GreaterThanOrEqualTo(1);
        RuleFor(x => x.MaxPlayers).GreaterThanOrEqualTo(1).When(x => x.MaxPlayers.HasValue);
        RuleFor(x => x.Version).GreaterThanOrEqualTo(0);
        RuleFor(x => x.EngineVersion).GreaterThanOrEqualTo(0);
        RuleFor(x => x.HostingMode).IsInEnum();
        RuleFor(x => x.ExternalEndpoint).NotEmpty().When(x => x.HostingMode == GameHostingMode.ExternalService);
        RuleFor(x => x.ExternalEndpoint).Empty().When(x => x.HostingMode == GameHostingMode.InProcess);
        RuleFor(x => x.ConfigurationIds).Must(HasUniqueIds).WithMessage("ConfigurationIds no puede tener ids repetidos.");
        RuleFor(x => x).Must(x => x.MaxPlayers is null || x.MaxPlayers >= x.MinPlayers).WithMessage("MaxPlayers no puede ser menor que MinPlayers.");
    }

    private static bool HasUniqueIds(IReadOnlyCollection<int>? ids)
        => ids is null || ids.Distinct().Count() == ids.Count;
}

public class ReplaceGameRequestValidator : AbstractValidator<ReplaceGameRequest>
{
    public ReplaceGameRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Slug).NotEmpty().MaximumLength(150);
        RuleFor(x => x.GameModule).NotEmpty().MaximumLength(100);
        RuleFor(x => x.MinPlayers).GreaterThanOrEqualTo(1);
        RuleFor(x => x.MaxPlayers).GreaterThanOrEqualTo(1).When(x => x.MaxPlayers.HasValue);
        RuleFor(x => x.Version).GreaterThanOrEqualTo(0);
        RuleFor(x => x.EngineVersion).GreaterThanOrEqualTo(0);
        RuleFor(x => x.HostingMode).IsInEnum();
        RuleFor(x => x.ExternalEndpoint).NotEmpty().When(x => x.HostingMode == GameHostingMode.ExternalService);
        RuleFor(x => x.ExternalEndpoint).Empty().When(x => x.HostingMode == GameHostingMode.InProcess);
        RuleFor(x => x.ConfigurationIds).Must(HasUniqueIds).WithMessage("ConfigurationIds no puede tener ids repetidos.");
        RuleFor(x => x).Must(x => x.MaxPlayers is null || x.MaxPlayers >= x.MinPlayers).WithMessage("MaxPlayers no puede ser menor que MinPlayers.");
    }

    private static bool HasUniqueIds(IReadOnlyCollection<int>? ids)
        => ids is null || ids.Distinct().Count() == ids.Count;
}

public class UpdateGameRequestValidator : AbstractValidator<UpdateGameRequest>
{
    public UpdateGameRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100).When(x => x.Name is not null);
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(150).When(x => x.DisplayName is not null);
        RuleFor(x => x.Slug).NotEmpty().MaximumLength(150).When(x => x.Slug is not null);
        RuleFor(x => x.GameModule).NotEmpty().MaximumLength(100).When(x => x.GameModule is not null);
        RuleFor(x => x.MinPlayers).GreaterThanOrEqualTo(1).When(x => x.MinPlayers.HasValue);
        RuleFor(x => x.MaxPlayers).GreaterThanOrEqualTo(1).When(x => x.MaxPlayers.HasValue);
        RuleFor(x => x.Version).GreaterThanOrEqualTo(0).When(x => x.Version.HasValue);
        RuleFor(x => x.EngineVersion).GreaterThanOrEqualTo(0).When(x => x.EngineVersion.HasValue);
        RuleFor(x => x.HostingMode).Must(x => x is null || Enum.IsDefined(x.Value)).WithMessage("HostingMode no es válido.");
        RuleFor(x => x).Must(HasAnyField).WithMessage("Debe enviar al menos un campo para actualizar.");
    }

    private static bool HasAnyField(UpdateGameRequest x)
        => x.Name is not null ||
           x.DisplayName is not null ||
           x.Slug is not null ||
           x.Description is not null ||
           x.Instructions is not null ||
           x.MinPlayers.HasValue ||
           x.MaxPlayers.HasValue ||
           x.MaxDuration.HasValue ||
           x.Version.HasValue ||
           x.EngineVersion.HasValue ||
           x.GameModule is not null ||
           x.HostingMode.HasValue ||
           x.ExternalEndpoint is not null ||
           x.Hidden.HasValue;
}
