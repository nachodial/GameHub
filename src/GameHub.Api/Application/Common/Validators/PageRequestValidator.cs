namespace GameHub.Application.Common.Validators;

using FluentValidation;
using GameHub.Application.Common.Models;

public class PageRequestValidator : AbstractValidator<PageRequest>
{
    public PageRequestValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, PageRequest.MaxPageSize);
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.Sort).MaximumLength(100)
            .Matches(@"^[-+]?\w+(,[-+]?\w+)*$").When(x => !string.IsNullOrEmpty(x.Sort))
            .WithMessage("Formato de sort inválido. Ej: -createdAt,status");
    }
}
