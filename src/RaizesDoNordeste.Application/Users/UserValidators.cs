using FluentValidation;
using RaizesDoNordeste.Application.Auth;

namespace RaizesDoNordeste.Application.Users;

public sealed class CreateStaffUserRequestValidator : AbstractValidator<CreateStaffUserRequest>
{
    public CreateStaffUserRequestValidator()
    {
        RuleFor(request => request.FullName).NotEmpty().MaximumLength(120);
        RuleFor(request => request.Email).NotEmpty().EmailAddress().MaximumLength(254);
        RuleFor(request => request.Password).StrongPassword();
        RuleFor(request => request.Role).NotNull();
    }
}

public sealed class SetUserStatusRequestValidator : AbstractValidator<SetUserStatusRequest>
{
    public SetUserStatusRequestValidator()
    {
        RuleFor(request => request.IsActive).NotNull();
    }
}
