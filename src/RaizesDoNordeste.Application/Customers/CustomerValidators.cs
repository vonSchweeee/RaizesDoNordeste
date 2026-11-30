using FluentValidation;

namespace RaizesDoNordeste.Application.Customers;

public sealed class UpdateCustomerProfileRequestValidator : AbstractValidator<UpdateCustomerProfileRequest>
{
    public UpdateCustomerProfileRequestValidator(TimeProvider timeProvider)
    {
        RuleFor(request => request.FullName).NotEmpty().MaximumLength(120);
        RuleFor(request => request.Phone).MaximumLength(20).Matches(@"^\+?[0-9 ()-]{8,20}$").When(request => request.Phone is not null);
        RuleFor(request => request.BirthDate)
            .Must(birthDate => birthDate < DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime) && birthDate > new DateOnly(1900, 1, 1))
            .When(request => request.BirthDate.HasValue)
            .WithMessage("Birth date must be a past date.");
    }
}

public sealed class ChangeConsentRequestValidator : AbstractValidator<ChangeConsentRequest>
{
    public ChangeConsentRequestValidator()
    {
        RuleFor(request => request.Purpose).NotNull();
        RuleFor(request => request.Granted).NotNull();
    }
}

public sealed class AnonymizeCustomerRequestValidator : AbstractValidator<AnonymizeCustomerRequest>
{
    public AnonymizeCustomerRequestValidator()
    {
        RuleFor(request => request.Reason).NotEmpty().MinimumLength(5).MaximumLength(300);
    }
}
