using RaizesDoNordeste.Domain.Common;
using RaizesDoNordeste.Domain.Orders;

namespace RaizesDoNordeste.Domain.Units;

public sealed class Unit
{
    private Unit()
    {
    }

    public Unit(
        string code,
        string name,
        string city,
        string state,
        Region region,
        KitchenType kitchenType,
        string timeZoneId,
        TimeOnly openingTime,
        TimeOnly closingTime,
        IEnumerable<OrderChannel> acceptedChannels,
        DateTimeOffset now,
        Guid? id = null)
    {
        Id = id ?? EntityId.New();
        Code = code;
        CreatedAt = now;
        IsActive = true;
        Update(name, city, state, region, kitchenType, timeZoneId, openingTime, closingTime, acceptedChannels, true);
    }

    public Guid Id { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string City { get; private set; } = string.Empty;

    public string State { get; private set; } = string.Empty;

    public Region Region { get; private set; }

    public KitchenType KitchenType { get; private set; }

    public string TimeZoneId { get; private set; } = string.Empty;

    public TimeOnly OpeningTime { get; private set; }

    public TimeOnly ClosingTime { get; private set; }

    public List<OrderChannel> AcceptedChannels { get; private set; } = [];

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public void Update(
        string name,
        string city,
        string state,
        Region region,
        KitchenType kitchenType,
        string timeZoneId,
        TimeOnly openingTime,
        TimeOnly closingTime,
        IEnumerable<OrderChannel> acceptedChannels,
        bool isActive)
    {
        Name = name;
        City = city;
        State = state.ToUpperInvariant();
        Region = region;
        KitchenType = kitchenType;
        TimeZoneId = timeZoneId;
        OpeningTime = openingTime;
        ClosingTime = closingTime;
        AcceptedChannels = acceptedChannels.Distinct().OrderBy(channel => channel).ToList();
        IsActive = isActive;
    }

    public DateTimeOffset ToLocalTime(DateTimeOffset instant) =>
        TimeZoneInfo.ConvertTime(instant, TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId));

    public bool IsOpenAt(DateTimeOffset instant) =>
        OperatingHours.IsOpen(OpeningTime, ClosingTime, TimeOnly.FromDateTime(ToLocalTime(instant).DateTime));

    public bool AcceptsChannel(OrderChannel channel) => AcceptedChannels.Contains(channel);

    public bool SupportsFullKitchenProducts => KitchenType == KitchenType.Full;
}
