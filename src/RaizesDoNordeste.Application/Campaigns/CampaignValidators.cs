using FluentValidation;
using RaizesDoNordeste.Domain.Loyalty;

namespace RaizesDoNordeste.Application.Campaigns;

public sealed class CreateCampaignRequestValidator : AbstractValidator<CreateCampaignRequest>
{
    public CreateCampaignRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(120);
        RuleFor(request => request.Description).MaximumLength(500);
        RuleFor(request => request.DiscountPercent)
            .NotNull()
            .GreaterThan(0)
            .LessThanOrEqualTo(Campaign.MaximumDiscountPercent)
            .PrecisionScale(5, 2, true);
        RuleFor(request => request.StartsAt).NotNull();
        RuleFor(request => request.EndsAt).NotNull().GreaterThan(request => request.StartsAt).When(request => request.StartsAt.HasValue);
        RuleFor(request => request.MinAge).InclusiveBetween(0, 120);
        RuleFor(request => request.MaxAge).InclusiveBetween(0, 120);
        RuleFor(request => request.MaxAge)
            .GreaterThanOrEqualTo(request => request.MinAge)
            .When(request => request.MinAge.HasValue && request.MaxAge.HasValue);
        RuleFor(request => request.MinOrdersInWindow).InclusiveBetween(1, 1000);
    }
}
