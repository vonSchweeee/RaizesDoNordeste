using FluentValidation;
using RaizesDoNordeste.Domain.Orders;

namespace RaizesDoNordeste.Application.Orders;

public sealed class CreateOrderRequestValidator : AbstractValidator<CreateOrderRequest>
{
    public CreateOrderRequestValidator()
    {
        RuleFor(request => request.UnitId).NotEmpty();
        RuleFor(request => request.Channel).NotNull().WithMessage("Channel is required: APP, KIOSK, COUNTER, PICKUP or WEB.");
        RuleFor(request => request.Items)
            .NotEmpty()
            .WithMessage("At least one item is required.")
            .Must(items => items is null || items.Count <= Order.MaximumItems)
            .WithMessage($"An order accepts at most {Order.MaximumItems} items.");
        RuleForEach(request => request.Items).ChildRules(item =>
        {
            item.RuleFor(line => line.ProductId).NotEmpty();
            item.RuleFor(line => line.Quantity).InclusiveBetween(1, Order.MaximumQuantityPerItem);
            item.RuleFor(line => line.Notes).MaximumLength(200);
        });
        RuleFor(request => request.PointsToRedeem).InclusiveBetween(0, 1_000_000);
        RuleFor(request => request.CampaignId).NotEqual(Guid.Empty);
    }
}

public sealed class ChangeOrderStatusRequestValidator : AbstractValidator<ChangeOrderStatusRequest>
{
    public ChangeOrderStatusRequestValidator()
    {
        RuleFor(request => request.Status).NotNull();
        RuleFor(request => request.PickupCode).MaximumLength(12);
    }
}

public sealed class CancelOrderRequestValidator : AbstractValidator<CancelOrderRequest>
{
    public CancelOrderRequestValidator()
    {
        RuleFor(request => request.Reason).NotEmpty().MinimumLength(3).MaximumLength(300);
    }
}

public sealed class ManualDiscountRequestValidator : AbstractValidator<ManualDiscountRequest>
{
    public ManualDiscountRequestValidator()
    {
        RuleFor(request => request.Amount).NotNull().GreaterThanOrEqualTo(0).LessThanOrEqualTo(10_000m).PrecisionScale(10, 2, true);
        RuleFor(request => request.Reason).NotEmpty().MinimumLength(3).MaximumLength(300);
    }
}
