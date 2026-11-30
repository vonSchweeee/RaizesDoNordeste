using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Npgsql;
using RaizesDoNordeste.Application.Abstractions;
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
using RaizesDoNordeste.Infrastructure.Persistence.Configurations;
using RaizesDoNordeste.Infrastructure.Persistence.Converters;
using RaizesDoNordeste.Infrastructure.Security;

namespace RaizesDoNordeste.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options, IPersonalDataProtector protector)
    : DbContext(options), IAppDbContext
{
    public DbSet<Unit> Units => Set<Unit>();

    public DbSet<Product> Products => Set<Product>();

    public DbSet<UnitProduct> UnitProducts => Set<UnitProduct>();

    public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();

    public DbSet<InventoryMovement> InventoryMovements => Set<InventoryMovement>();

    public DbSet<User> Users => Set<User>();

    public DbSet<Consent> Consents => Set<Consent>();

    public DbSet<LoyaltyAccount> LoyaltyAccounts => Set<LoyaltyAccount>();

    public DbSet<LoyaltyTransaction> LoyaltyTransactions => Set<LoyaltyTransaction>();

    public DbSet<Campaign> Campaigns => Set<Campaign>();

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    public DbSet<OrderStatusHistory> OrderStatusHistory => Set<OrderStatusHistory>();

    public DbSet<Payment> Payments => Set<Payment>();

    public DbSet<PaymentWebhookEvent> PaymentWebhookEvents => Set<PaymentWebhookEvent>();

    public DbSet<UnitGoal> UnitGoals => Set<UnitGoal>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public async Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken)
    {
        if (Database.CurrentTransaction is not null)
        {
            return await operation(cancellationToken);
        }

        await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
        var result = await operation(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public void ClearChanges() => ChangeTracker.Clear();

    public bool IsUniqueViolation(Exception exception) =>
        exception switch
        {
            PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } => true,
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } => true,
            _ => false
        };

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>();
        configurationBuilder.Properties<decimal>().HavePrecision(12, 2);
        configurationBuilder.Properties<string>().HaveMaxLength(300);
        ApplyEnumConversion<Region>(configurationBuilder);
        ApplyEnumConversion<KitchenType>(configurationBuilder);
        ApplyEnumConversion<ProductCategory>(configurationBuilder);
        ApplyEnumConversion<InventoryMovementType>(configurationBuilder);
        ApplyEnumConversion<OrderChannel>(configurationBuilder);
        ApplyEnumConversion<OrderStatus>(configurationBuilder);
        ApplyEnumConversion<PromotionDiscountSource>(configurationBuilder);
        ApplyEnumConversion<PaymentMethod>(configurationBuilder);
        ApplyEnumConversion<PaymentStatus>(configurationBuilder);
        ApplyEnumConversion<LoyaltyTier>(configurationBuilder);
        ApplyEnumConversion<LoyaltyTransactionType>(configurationBuilder);
        ApplyEnumConversion<ConsentPurpose>(configurationBuilder);
        ApplyEnumConversion<UserRole>(configurationBuilder);
        ApplyEnumConversion<AuditAction>(configurationBuilder);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        UserConfiguration.ConfigureEncryption(modelBuilder, new EncryptedStringConverter(protector));
        UseApplicationGeneratedKeys(modelBuilder);
    }

    private static void UseApplicationGeneratedKeys(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.FindPrimaryKey()?.Properties ?? [])
            {
                if (property.ClrType == typeof(Guid))
                {
                    property.ValueGenerated = ValueGenerated.Never;
                }
            }
        }
    }

    private static void ApplyEnumConversion<TEnum>(ModelConfigurationBuilder configurationBuilder)
        where TEnum : struct, Enum =>
        configurationBuilder.Properties<TEnum>().HaveConversion<UpperSnakeEnumConverter<TEnum>>().HaveMaxLength(40);
}
