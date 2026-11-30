using Microsoft.EntityFrameworkCore;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Domain.Loyalty;
using RaizesDoNordeste.Domain.Orders;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Application.Loyalty;

public sealed class CustomerSegments(IAppDbContext db)
{
    public Task<int> PaidOrdersInWindowAsync(Guid customerId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var windowStart = LoyaltyPolicy.FrequencyWindowStart(now);
        return db.Orders.CountAsync(
            order => order.CustomerId == customerId &&
                     order.PaidAt != null &&
                     order.PaidAt >= windowStart &&
                     order.Status != OrderStatus.Cancelled,
            cancellationToken);
    }

    public async Task<Dictionary<Guid, int>> PaidOrdersInWindowByCustomerAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var windowStart = LoyaltyPolicy.FrequencyWindowStart(now);
        return await db.Orders
            .Where(order => order.CustomerId != null &&
                            order.PaidAt != null &&
                            order.PaidAt >= windowStart &&
                            order.Status != OrderStatus.Cancelled)
            .GroupBy(order => order.CustomerId!.Value)
            .Select(group => new { CustomerId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.CustomerId, row => row.Count, cancellationToken);
    }

    public async Task<CustomerSegmentProfile> ProfileAsync(User customer, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var paidOrders = await PaidOrdersInWindowAsync(customer.Id, now, cancellationToken);
        return new CustomerSegmentProfile(
            customer.AgeOn(DateOnly.FromDateTime(now.UtcDateTime)),
            paidOrders,
            customer.HasMarketingConsent);
    }
}
