using FluentValidation;

namespace RaizesDoNordeste.Application.Auth;

public static class PasswordRules
{
    public static IRuleBuilderOptions<T, string> StrongPassword<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty()
            .MinimumLength(8)
            .MaximumLength(128)
            .Matches("[A-Z]").WithMessage("Password must contain an upper-case letter.")
            .Matches("[a-z]").WithMessage("Password must contain a lower-case letter.")
            .Matches("[0-9]").WithMessage("Password must contain a digit.");
}

public sealed class RegisterCustomerRequestValidator : AbstractValidator<RegisterCustomerRequest>
{
    public RegisterCustomerRequestValidator(TimeProvider timeProvider)
    {
        RuleFor(request => request.FullName).NotEmpty().MaximumLength(120);
        RuleFor(request => request.Email).NotEmpty().EmailAddress().MaximumLength(254);
        RuleFor(request => request.Password).StrongPassword();
        RuleFor(request => request.Phone).MaximumLength(20).Matches(@"^\+?[0-9 ()-]{8,20}$").When(request => request.Phone is not null);
        RuleFor(request => request.BirthDate)
            .Must(birthDate => birthDate < DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime) && birthDate > new DateOnly(1900, 1, 1))
            .When(request => request.BirthDate.HasValue)
            .WithMessage("Birth date must be a past date.");
        RuleFor(request => request.AcceptTerms).Equal(true).WithMessage("The terms of service must be accepted.");
    }
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(request => request.Email).NotEmpty().MaximumLength(254);
        RuleFor(request => request.Password).NotEmpty().MaximumLength(128);
    }
}
