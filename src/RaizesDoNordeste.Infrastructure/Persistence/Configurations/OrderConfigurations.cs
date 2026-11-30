using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RaizesDoNordeste.Domain.Catalog;
using RaizesDoNordeste.Domain.Loyalty;
using RaizesDoNordeste.Domain.Orders;
using RaizesDoNordeste.Domain.Units;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Infrastructure.Persistence.Configurations;

public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders", table =>
        {
            table.HasCheckConstraint("ck_orders_total", "total >= 0 AND subtotal >= 0");
            table.HasCheckConstraint(
                "ck_orders_discount_cap",
                "promotion_discount_amount + points_discount_amount + manual_discount_amount <= round(subtotal * 0.5, 2)");
            table.HasCheckConstraint("ck_orders_points", "points_redeemed >= 0 AND points_earned >= 0");
        });
        builder.HasKey(order => order.Id);
        builder.Property(order => order.Code).HasMaxLength(6);
        builder.Property(order => order.PromotionDiscountPercent).HasPrecision(5, 2);
        builder.Property(order => order.IdempotencyKey).HasMaxLength(100);
        builder.Property(order => order.IdempotencyFingerprint).HasMaxLength(64);
        builder.Property(order => order.Version).IsRowVersion();
        builder.HasIndex(order => new { order.CreatedByUserId, order.IdempotencyKey }).IsUnique();
        builder.HasIndex(order => new { order.UnitId, order.Status, order.CreatedAt });
        builder.HasIndex(order => new { order.UnitId, order.Code });
        builder.HasIndex(order => new { order.CustomerId, order.PaidAt });
        builder.HasIndex(order => new { order.Status, order.PaidAt });
        builder.HasOne<Unit>().WithMany().HasForeignKey(order => order.UnitId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(order => order.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(order => order.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Campaign>().WithMany().HasForeignKey(order => order.CampaignId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(order => order.Items).WithOne().HasForeignKey(item => item.OrderId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(order => order.Items).HasField("_items").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(order => order.StatusHistory).WithOne().HasForeignKey(entry => entry.OrderId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(order => order.StatusHistory).HasField("_statusHistory").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("order_items", table =>
            table.HasCheckConstraint("ck_order_items_quantity", "quantity BETWEEN 1 AND 20"));
        builder.HasKey(item => item.Id);
        builder.Property(item => item.ProductName).HasMaxLength(120);
        builder.Property(item => item.Notes).HasMaxLength(200);
        builder.HasIndex(item => item.OrderId);
        builder.HasIndex(item => item.ProductId);
        builder.HasOne<Product>().WithMany().HasForeignKey(item => item.ProductId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class OrderStatusHistoryConfiguration : IEntityTypeConfiguration<OrderStatusHistory>
{
    public void Configure(EntityTypeBuilder<OrderStatusHistory> builder)
    {
        builder.ToTable("order_status_history");
        builder.HasKey(entry => entry.Id);
        builder.HasIndex(entry => new { entry.OrderId, entry.ChangedAt });
        builder.HasIndex(entry => new { entry.ToStatus, entry.ChangedAt });
        builder.HasOne<User>().WithMany().HasForeignKey(entry => entry.ChangedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
