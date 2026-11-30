using Microsoft.EntityFrameworkCore;
using RaizesDoNordeste.Domain.Auditing;
using RaizesDoNordeste.Domain.Catalog;
using RaizesDoNordeste.Domain.Goals;
using RaizesDoNordeste.Domain.Inventory;
using RaizesDoNordeste.Domain.Loyalty;
using RaizesDoNordeste.Domain.Orders;
using RaizesDoNordeste.Domain.Payments;
using RaizesDoNordeste.Domain.Privacy;
using RaizesDoNordeste.Domain.Units;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Application.Abstractions;

public interface IAppDbContext
{
    DbSet<Unit> Units { get; }

    DbSet<Product> Products { get; }

    DbSet<UnitProduct> UnitProducts { get; }

    DbSet<InventoryItem> InventoryItems { get; }

    DbSet<InventoryMovement> InventoryMovements { get; }

    DbSet<User> Users { get; }

    DbSet<Consent> Consents { get; }

    DbSet<LoyaltyAccount> LoyaltyAccounts { get; }

    DbSet<LoyaltyTransaction> LoyaltyTransactions { get; }

    DbSet<Campaign> Campaigns { get; }

    DbSet<Order> Orders { get; }

    DbSet<OrderItem> OrderItems { get; }

    DbSet<OrderStatusHistory> OrderStatusHistory { get; }

    DbSet<Payment> Payments { get; }

    DbSet<PaymentWebhookEvent> PaymentWebhookEvents { get; }

    DbSet<UnitGoal> UnitGoals { get; }

    DbSet<AuditLog> AuditLogs { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken);

    void ClearChanges();

    bool IsUniqueViolation(Exception exception);
}
