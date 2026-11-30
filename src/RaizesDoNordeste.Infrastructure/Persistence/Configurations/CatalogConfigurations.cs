using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RaizesDoNordeste.Domain.Catalog;
using RaizesDoNordeste.Domain.Inventory;
using RaizesDoNordeste.Domain.Units;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Infrastructure.Persistence.Configurations;

public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products", table =>
        {
            table.HasCheckConstraint("ck_products_base_price", "base_price > 0");
            table.HasCheckConstraint(
                "ck_products_season",
                "(season_start_month IS NULL AND season_end_month IS NULL) OR (season_start_month BETWEEN 1 AND 12 AND season_end_month BETWEEN 1 AND 12)");
        });
        builder.HasKey(product => product.Id);
        builder.Property(product => product.Sku).HasMaxLength(30);
        builder.HasIndex(product => product.Sku).IsUnique();
        builder.Property(product => product.Name).HasMaxLength(120);
        builder.Property(product => product.Description).HasMaxLength(500);
    }
}

public sealed class UnitProductConfiguration : IEntityTypeConfiguration<UnitProduct>
{
    public void Configure(EntityTypeBuilder<UnitProduct> builder)
    {
        builder.ToTable("unit_products");
        builder.HasKey(offering => new { offering.UnitId, offering.ProductId });
        builder.HasOne<Unit>().WithMany().HasForeignKey(offering => offering.UnitId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(offering => offering.Product).WithMany().HasForeignKey(offering => offering.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(offering => offering.ProductId);
    }
}

public sealed class InventoryItemConfiguration : IEntityTypeConfiguration<InventoryItem>
{
    public void Configure(EntityTypeBuilder<InventoryItem> builder)
    {
        builder.ToTable("inventory_items", table =>
        {
            table.HasCheckConstraint("ck_inventory_items_quantity", "quantity >= 0");
            table.HasCheckConstraint("ck_inventory_items_minimum_quantity", "minimum_quantity >= 0");
        });
        builder.HasKey(item => new { item.UnitId, item.ProductId });
        builder.HasOne<Unit>().WithMany().HasForeignKey(item => item.UnitId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Product>().WithMany().HasForeignKey(item => item.ProductId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InventoryMovementConfiguration : IEntityTypeConfiguration<InventoryMovement>
{
    public void Configure(EntityTypeBuilder<InventoryMovement> builder)
    {
        builder.ToTable("inventory_movements");
        builder.HasKey(movement => movement.Id);
        builder.HasIndex(movement => new { movement.UnitId, movement.ProductId, movement.OccurredAt });
        builder.HasIndex(movement => movement.OrderId);
        builder.HasOne<Unit>().WithMany().HasForeignKey(movement => movement.UnitId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Product>().WithMany().HasForeignKey(movement => movement.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(movement => movement.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
