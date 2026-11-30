using RaizesDoNordeste.Domain.Orders;
using RaizesDoNordeste.Domain.Units;

namespace RaizesDoNordeste.Application.Units;

public sealed record CreateUnitRequest(
    string Code,
    string Name,
    string City,
    string State,
    Region? Region,
    KitchenType? KitchenType,
    string TimeZoneId,
    TimeOnly? OpeningTime,
    TimeOnly? ClosingTime,
    IReadOnlyList<OrderChannel>? AcceptedChannels);

public sealed record UpdateUnitRequest(
    string Name,
    string City,
    string State,
    Region? Region,
    KitchenType? KitchenType,
    string TimeZoneId,
    TimeOnly? OpeningTime,
    TimeOnly? ClosingTime,
    IReadOnlyList<OrderChannel>? AcceptedChannels,
    bool? IsActive);

public sealed record UnitResponse(
    Guid Id,
    string Code,
    string Name,
    string City,
    string State,
    Region Region,
    KitchenType KitchenType,
    string TimeZoneId,
    TimeOnly OpeningTime,
    TimeOnly ClosingTime,
    IReadOnlyList<OrderChannel> AcceptedChannels,
    bool IsActive,
    bool IsOpenNow);

public sealed record SetUnitGoalRequest(decimal? RevenueTarget, int? OrdersTarget);

public sealed record UnitGoalResponse(Guid UnitId, int Year, int Month, decimal RevenueTarget, int OrdersTarget);
