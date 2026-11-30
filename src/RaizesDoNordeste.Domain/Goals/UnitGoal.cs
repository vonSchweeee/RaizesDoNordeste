using RaizesDoNordeste.Domain.Common;

namespace RaizesDoNordeste.Domain.Goals;

public sealed class UnitGoal
{
    private UnitGoal()
    {
    }

    public UnitGoal(Guid unitId, int year, int month, decimal revenueTarget, int ordersTarget)
    {
        UnitId = unitId;
        Year = year;
        Month = month;
        Update(revenueTarget, ordersTarget);
    }

    public Guid UnitId { get; private set; }

    public int Year { get; private set; }

    public int Month { get; private set; }

    public decimal RevenueTarget { get; private set; }

    public int OrdersTarget { get; private set; }

    public void Update(decimal revenueTarget, int ordersTarget)
    {
        RevenueTarget = Money.Round(revenueTarget);
        OrdersTarget = ordersTarget;
    }
}
