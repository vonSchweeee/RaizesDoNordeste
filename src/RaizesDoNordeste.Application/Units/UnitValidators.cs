using FluentValidation;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Domain.Orders;

namespace RaizesDoNordeste.Application.Units;

public static class UnitRules
{
    public static readonly string[] BrazilianStates =
    [
        "AC", "AL", "AP", "AM", "BA", "CE", "DF", "ES", "GO", "MA", "MT", "MS", "MG", "PA",
        "PB", "PR", "PE", "PI", "RJ", "RN", "RS", "RO", "RR", "SC", "SP", "SE", "TO"
    ];

    public static void ApplyCommonRules<T>(
        AbstractValidator<T> validator,
        Func<T, string> name,
        Func<T, string> city,
        Func<T, string> state,
        Func<T, object?> region,
        Func<T, object?> kitchenType,
        Func<T, string> timeZoneId,
        Func<T, TimeOnly?> openingTime,
        Func<T, TimeOnly?> closingTime,
        Func<T, IReadOnlyList<OrderChannel>?> acceptedChannels)
    {
        validator.RuleFor(request => name(request)).NotEmpty().MaximumLength(120).OverridePropertyName("name").WithName("name");
        validator.RuleFor(request => city(request)).NotEmpty().MaximumLength(80).OverridePropertyName("city").WithName("city");
        validator.RuleFor(request => state(request))
            .NotEmpty()
            .Must(value => BrazilianStates.Contains(value?.ToUpperInvariant()))
            .WithMessage("State must be a valid Brazilian state code.")
            .OverridePropertyName("state").WithName("state");
        validator.RuleFor(request => region(request)).NotNull().OverridePropertyName("region").WithName("region");
        validator.RuleFor(request => kitchenType(request)).NotNull().OverridePropertyName("kitchenType").WithName("kitchenType");
        validator.RuleFor(request => timeZoneId(request))
            .Must(Clock.IsValidTimeZone)
            .WithMessage("Time zone must be a valid IANA time zone, e.g. America/Recife.")
            .OverridePropertyName("timeZoneId").WithName("timeZoneId");
        validator.RuleFor(request => openingTime(request)).NotNull().OverridePropertyName("openingTime").WithName("openingTime");
        validator.RuleFor(request => closingTime(request)).NotNull().OverridePropertyName("closingTime").WithName("closingTime");
        validator.RuleFor(request => acceptedChannels(request))
            .NotEmpty()
            .WithMessage("At least one accepted channel is required.")
            .OverridePropertyName("acceptedChannels").WithName("acceptedChannels");
    }
}

public sealed class CreateUnitRequestValidator : AbstractValidator<CreateUnitRequest>
{
    public CreateUnitRequestValidator()
    {
        RuleFor(request => request.Code).NotEmpty().Matches("^[A-Z0-9-]{3,20}$").WithMessage("Code must have 3 to 20 upper-case letters, digits or hyphens.");
        UnitRules.ApplyCommonRules(
            this,
            request => request.Name,
            request => request.City,
            request => request.State,
            request => request.Region,
            request => request.KitchenType,
            request => request.TimeZoneId,
            request => request.OpeningTime,
            request => request.ClosingTime,
            request => request.AcceptedChannels);
    }
}

public sealed class UpdateUnitRequestValidator : AbstractValidator<UpdateUnitRequest>
{
    public UpdateUnitRequestValidator()
    {
        UnitRules.ApplyCommonRules(
            this,
            request => request.Name,
            request => request.City,
            request => request.State,
            request => request.Region,
            request => request.KitchenType,
            request => request.TimeZoneId,
            request => request.OpeningTime,
            request => request.ClosingTime,
            request => request.AcceptedChannels);
        RuleFor(request => request.IsActive).NotNull();
    }
}

public sealed class SetUnitGoalRequestValidator : AbstractValidator<SetUnitGoalRequest>
{
    public SetUnitGoalRequestValidator()
    {
        RuleFor(request => request.RevenueTarget).NotNull().GreaterThanOrEqualTo(0).LessThanOrEqualTo(100_000_000m).PrecisionScale(12, 2, true);
        RuleFor(request => request.OrdersTarget).NotNull().GreaterThanOrEqualTo(0).LessThanOrEqualTo(10_000_000);
    }
}
