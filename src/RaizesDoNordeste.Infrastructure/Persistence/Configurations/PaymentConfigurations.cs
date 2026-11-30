using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RaizesDoNordeste.Domain.Auditing;
using RaizesDoNordeste.Domain.Orders;
using RaizesDoNordeste.Domain.Payments;

namespace RaizesDoNordeste.Infrastructure.Persistence.Configurations;

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments", table => table.HasCheckConstraint("ck_payments_amount", "amount >= 0"));
        builder.HasKey(payment => payment.Id);
        builder.Property(payment => payment.IdempotencyKey).HasMaxLength(100);
        builder.Property(payment => payment.GatewayPaymentId).HasMaxLength(100);
        builder.Property(payment => payment.FailureReason).HasMaxLength(200);
        builder.Property(payment => payment.Version).IsRowVersion();
        builder.HasIndex(payment => new { payment.OrderId, payment.IdempotencyKey }).IsUnique();
        builder.HasIndex(payment => payment.OrderId)
            .IsUnique()
            .HasDatabaseName("ux_payments_one_active_per_order")
            .HasFilter("status IN ('PENDING', 'FAILED', 'APPROVED')");
        builder.HasIndex(payment => new { payment.Status, payment.UpdatedAt });
        builder.HasIndex(payment => payment.GatewayPaymentId);
        builder.HasOne<Order>().WithMany().HasForeignKey(payment => payment.OrderId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PaymentWebhookEventConfiguration : IEntityTypeConfiguration<PaymentWebhookEvent>
{
    public void Configure(EntityTypeBuilder<PaymentWebhookEvent> builder)
    {
        builder.ToTable("payment_webhook_events");
        builder.HasKey(webhookEvent => webhookEvent.Id);
        builder.Property(webhookEvent => webhookEvent.EventId).HasMaxLength(100);
        builder.HasIndex(webhookEvent => webhookEvent.EventId).IsUnique();
        builder.Property(webhookEvent => webhookEvent.Type).HasMaxLength(40);
        builder.Property(webhookEvent => webhookEvent.Payload).HasColumnType("jsonb");
        builder.HasOne<Payment>().WithMany().HasForeignKey(webhookEvent => webhookEvent.PaymentId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("audit_logs");
        builder.HasKey(log => log.Id);
        builder.Property(log => log.EntityType).HasMaxLength(60);
        builder.Property(log => log.EntityId).HasMaxLength(120);
        builder.Property(log => log.IpAddress).HasMaxLength(64);
        builder.Property(log => log.CorrelationId).HasMaxLength(100);
        builder.Property(log => log.Details).HasColumnType("jsonb");
        builder.HasIndex(log => log.OccurredAt);
        builder.HasIndex(log => new { log.Action, log.OccurredAt });
        builder.HasIndex(log => new { log.EntityType, log.EntityId });
        builder.HasIndex(log => new { log.UnitId, log.OccurredAt });
    }
}
