using FluentValidation;
using RaizesDoNordeste.Domain.Payments;

namespace RaizesDoNordeste.Application.Payments;

public sealed class RequestPaymentRequestValidator : AbstractValidator<RequestPaymentRequest>
{
    public RequestPaymentRequestValidator()
    {
        RuleFor(request => request.Method).NotNull().WithMessage("Method is required: PIX, CREDIT_CARD or DEBIT_CARD.");
        RuleFor(request => request.CardToken)
            .NotEmpty()
            .When(request => request.Method is PaymentMethod.CreditCard or PaymentMethod.DebitCard)
            .WithMessage("A card token issued by the payment provider is required for card payments.");
        RuleFor(request => request.CardToken).MaximumLength(100).Matches("^[A-Za-z0-9_-]*$");
    }
}
