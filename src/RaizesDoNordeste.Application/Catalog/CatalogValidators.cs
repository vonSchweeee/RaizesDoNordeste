using FluentValidation;

namespace RaizesDoNordeste.Application.Catalog;

public sealed class CreateProductRequestValidator : AbstractValidator<CreateProductRequest>
{
    public CreateProductRequestValidator()
    {
        RuleFor(request => request.Sku).NotEmpty().Matches("^[A-Za-z0-9-]{3,30}$").WithMessage("SKU must have 3 to 30 letters, digits or hyphens.");
        RuleFor(request => request.Name).NotEmpty().MaximumLength(120);
        RuleFor(request => request.Description).MaximumLength(500);
        RuleFor(request => request.Category).NotNull();
        RuleFor(request => request.BasePrice).NotNull().GreaterThan(0).LessThanOrEqualTo(10_000m).PrecisionScale(10, 2, true);
        RuleFor(request => request.RequiresFullKitchen).NotNull();
        RuleFor(request => request.SeasonStartMonth).InclusiveBetween(1, 12);
        RuleFor(request => request.SeasonEndMonth).InclusiveBetween(1, 12);
        RuleFor(request => request)
            .Must(request => request.SeasonStartMonth.HasValue == request.SeasonEndMonth.HasValue)
            .WithName("seasonStartMonth")
            .WithMessage("Season start and end months must be informed together.");
    }
}

public sealed class UpdateProductRequestValidator : AbstractValidator<UpdateProductRequest>
{
    public UpdateProductRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(120);
        RuleFor(request => request.Description).MaximumLength(500);
        RuleFor(request => request.Category).NotNull();
        RuleFor(request => request.BasePrice).NotNull().GreaterThan(0).LessThanOrEqualTo(10_000m).PrecisionScale(10, 2, true);
        RuleFor(request => request.RequiresFullKitchen).NotNull();
        RuleFor(request => request.IsActive).NotNull();
        RuleFor(request => request.SeasonStartMonth).InclusiveBetween(1, 12);
        RuleFor(request => request.SeasonEndMonth).InclusiveBetween(1, 12);
        RuleFor(request => request)
            .Must(request => request.SeasonStartMonth.HasValue == request.SeasonEndMonth.HasValue)
            .WithName("seasonStartMonth")
            .WithMessage("Season start and end months must be informed together.");
    }
}

public sealed class UpsertOfferingRequestValidator : AbstractValidator<UpsertOfferingRequest>
{
    public UpsertOfferingRequestValidator()
    {
        RuleFor(request => request.PriceOverride).GreaterThan(0).PrecisionScale(10, 2, true);
        RuleFor(request => request.RegionalNotes).MaximumLength(300);
        RuleFor(request => request.MinimumStock).InclusiveBetween(0, 100_000);
    }
}

public sealed class SetOfferingAvailabilityRequestValidator : AbstractValidator<SetOfferingAvailabilityRequest>
{
    public SetOfferingAvailabilityRequestValidator()
    {
        RuleFor(request => request.IsAvailable).NotNull();
    }
}
