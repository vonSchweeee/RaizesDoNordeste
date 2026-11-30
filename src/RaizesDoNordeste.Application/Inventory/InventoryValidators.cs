using FluentValidation;
using RaizesDoNordeste.Domain.Inventory;

namespace RaizesDoNordeste.Application.Inventory;

public sealed class RegisterStockMovementRequestValidator : AbstractValidator<RegisterStockMovementRequest>
{
    public RegisterStockMovementRequestValidator()
    {
        RuleFor(request => request.ProductId).NotEmpty();
        RuleFor(request => request.Type)
            .NotNull()
            .Must(type => type is InventoryMovementType.Entry or InventoryMovementType.Loss or InventoryMovementType.Adjustment)
            .WithMessage("Type must be ENTRY, LOSS or ADJUSTMENT.");
        RuleFor(request => request.Quantity).NotNull().InclusiveBetween(0, 100_000);
        RuleFor(request => request.Quantity)
            .GreaterThan(0)
            .When(request => request.Type is InventoryMovementType.Entry or InventoryMovementType.Loss)
            .WithMessage("Quantity must be greater than zero for entries and losses.");
        RuleFor(request => request.Reason).NotEmpty().MinimumLength(3).MaximumLength(300);
        RuleFor(request => request.MinimumQuantity).InclusiveBetween(0, 100_000);
    }
}
