using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using RaizesDoNordeste.Domain.Loyalty;
using RaizesDoNordeste.Domain.Privacy;
using RaizesDoNordeste.Domain.Units;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Infrastructure.Persistence.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public static void ConfigureEncryption(ModelBuilder modelBuilder, ValueConverter converter)
    {
        var user = modelBuilder.Entity<User>();
        user.Property(candidate => candidate.FullName).HasConversion(converter).HasMaxLength(512);
        user.Property(candidate => candidate.Phone).HasConversion(converter).HasMaxLength(256);
    }

    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.HasKey(user => user.Id);
        builder.Property(user => user.Email).HasMaxLength(254);
        builder.HasIndex(user => user.Email).IsUnique();
        builder.Property(user => user.PasswordHash).HasMaxLength(512);
        builder.HasIndex(user => new { user.Role, user.UnitId });
        builder.HasOne<Unit>().WithMany().HasForeignKey(user => user.UnitId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ConsentConfiguration : IEntityTypeConfiguration<Consent>
{
    public void Configure(EntityTypeBuilder<Consent> builder)
    {
        builder.ToTable("consents");
        builder.HasKey(consent => consent.Id);
        builder.Property(consent => consent.PolicyVersion).HasMaxLength(20);
        builder.Property(consent => consent.IpAddress).HasMaxLength(64);
        builder.HasIndex(consent => new { consent.UserId, consent.Purpose, consent.RecordedAt });
        builder.HasOne<User>().WithMany().HasForeignKey(consent => consent.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class LoyaltyAccountConfiguration : IEntityTypeConfiguration<LoyaltyAccount>
{
    public void Configure(EntityTypeBuilder<LoyaltyAccount> builder)
    {
        builder.ToTable("loyalty_accounts", table => table.HasCheckConstraint("ck_loyalty_accounts_points_balance", "points_balance >= 0"));
        builder.HasKey(account => account.CustomerId);
        builder.HasOne<User>().WithOne().HasForeignKey<LoyaltyAccount>(account => account.CustomerId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class LoyaltyTransactionConfiguration : IEntityTypeConfiguration<LoyaltyTransaction>
{
    public void Configure(EntityTypeBuilder<LoyaltyTransaction> builder)
    {
        builder.ToTable("loyalty_transactions");
        builder.HasKey(transaction => transaction.Id);
        builder.HasIndex(transaction => new { transaction.CustomerId, transaction.OccurredAt });
        builder.HasIndex(transaction => transaction.OrderId);
        builder.HasOne<User>().WithMany().HasForeignKey(transaction => transaction.CustomerId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CampaignConfiguration : IEntityTypeConfiguration<Campaign>
{
    public void Configure(EntityTypeBuilder<Campaign> builder)
    {
        builder.ToTable("campaigns", table =>
        {
            table.HasCheckConstraint("ck_campaigns_discount_percent", "discount_percent > 0 AND discount_percent <= 50");
            table.HasCheckConstraint("ck_campaigns_period", "ends_at > starts_at");
        });
        builder.HasKey(campaign => campaign.Id);
        builder.Property(campaign => campaign.Name).HasMaxLength(120);
        builder.Property(campaign => campaign.Description).HasMaxLength(500);
        builder.Property(campaign => campaign.DiscountPercent).HasPrecision(5, 2);
        builder.Property(campaign => campaign.MinOrdersInWindow).HasColumnName("min_orders_in_window");
        builder.HasIndex(campaign => new { campaign.IsActive, campaign.StartsAt, campaign.EndsAt });
    }
}
