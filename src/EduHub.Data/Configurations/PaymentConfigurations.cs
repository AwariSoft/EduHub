using EduHub.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduHub.Data.Configurations;

// Delete behaviour: nothing in the payment area cascades. Inbox, ledger and reservation rows are kept for audit.
public class StripeEventConfiguration : IEntityTypeConfiguration<StripeEvent>
{
    public void Configure(EntityTypeBuilder<StripeEvent> builder)
    {
        builder.ToTable("StripeEvent", t => t.HasCheckConstraint("CK_StripeEvent_Attempts", "[Attempts] >= 0"));

        builder.HasKey(e => e.StripeEventId);
        builder.Property(e => e.EventId).HasMaxLength(255).IsRequired();
        builder.Property(e => e.EventType).HasMaxLength(100).IsRequired();
        builder.Property(e => e.LastError).HasMaxLength(2000);
        builder.Property(e => e.ReceivedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");

        // Unique EventId makes webhook delivery idempotent (ADR-0009).
        builder.HasIndex(e => e.EventId).IsUnique().HasDatabaseName("UX_StripeEvent_EventId");
        // Serves the reconciliation scan for events that were received but not processed.
        builder.HasIndex(e => e.ReceivedAtUtc).HasFilter("[ProcessedAtUtc] IS NULL")
            .HasDatabaseName("IX_StripeEvent_Unprocessed");
    }
}

public class OrderRefundConfiguration : IEntityTypeConfiguration<OrderRefund>
{
    public void Configure(EntityTypeBuilder<OrderRefund> builder)
    {
        builder.ToTable("OrderRefund", t =>
            t.HasCheckConstraint("CK_OrderRefund_Amount", "[Amount] > 0"));

        builder.HasKey(r => r.OrderRefundId);
        builder.Property(r => r.StripeRefundId).HasMaxLength(255).IsRequired();
        builder.Property(r => r.Amount).HasPrecision(19, 4).IsRequired();
        builder.Property(r => r.Currency).HasMaxLength(3).IsRequired();
        builder.Property(r => r.CreatedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasIndex(r => r.StripeRefundId).IsUnique().HasDatabaseName("UX_OrderRefund_StripeRefundId");
        builder.HasIndex(r => r.OrderId).HasDatabaseName("IX_OrderRefund_OrderId");

        builder.HasOne(r => r.Order)
            .WithMany()
            .HasForeignKey(r => r.OrderId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public class OrderItemRefundConfiguration : IEntityTypeConfiguration<OrderItemRefund>
{
    public void Configure(EntityTypeBuilder<OrderItemRefund> builder)
    {
        builder.ToTable("OrderItemRefund", t =>
        {
            t.HasCheckConstraint("CK_OrderItemRefund_Amount", "[Amount] > 0");
            t.HasCheckConstraint("CK_OrderItemRefund_Reversal",
                "[PlatformFeeReversed] >= 0 AND [InstructorEarningReversed] >= 0 AND [PlatformFeeReversed] + [InstructorEarningReversed] = [Amount]");
        });

        builder.HasKey(r => r.OrderItemRefundId);
        builder.Property(r => r.Amount).HasPrecision(19, 4).IsRequired();
        builder.Property(r => r.PlatformFeeReversed).HasPrecision(19, 4).IsRequired();
        builder.Property(r => r.InstructorEarningReversed).HasPrecision(19, 4).IsRequired();

        builder.HasIndex(r => new { r.OrderRefundId, r.OrderItemId }).IsUnique()
            .HasDatabaseName("UX_OrderItemRefund_Refund_Item");
        builder.HasIndex(r => r.OrderItemId).HasDatabaseName("IX_OrderItemRefund_OrderItemId");

        builder.HasOne(r => r.OrderRefund)
            .WithMany(x => x.ItemRefunds)
            .HasForeignKey(r => r.OrderRefundId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(r => r.OrderItem)
            .WithMany()
            .HasForeignKey(r => r.OrderItemId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public class CouponReservationConfiguration : IEntityTypeConfiguration<CouponReservation>
{
    public void Configure(EntityTypeBuilder<CouponReservation> builder)
    {
        builder.ToTable("CouponReservation", t =>
            t.HasCheckConstraint("CK_CouponReservation_Status", "[Status] IN (0,1,2)"));

        builder.HasKey(r => r.CouponReservationId);
        builder.Property(r => r.Status).HasConversion<byte>().IsRequired();
        builder.Property(r => r.CreatedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");

        // An order holds at most one coupon reservation.
        builder.HasIndex(r => r.OrderId).IsUnique().HasDatabaseName("UX_CouponReservation_Order");
        builder.HasIndex(r => new { r.CouponId, r.Status }).HasDatabaseName("IX_CouponReservation_Coupon_Status");
        // Serves the expiry sweep that releases abandoned holds.
        builder.HasIndex(r => r.ExpiresAtUtc).HasFilter("[Status] = 0").HasDatabaseName("IX_CouponReservation_Held_Expiry");

        builder.HasOne(r => r.Coupon)
            .WithMany()
            .HasForeignKey(r => r.CouponId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(r => r.Student)
            .WithMany()
            .HasForeignKey(r => r.StudentId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(r => r.Order)
            .WithMany()
            .HasForeignKey(r => r.OrderId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public class PaymentDiscrepancyConfiguration : IEntityTypeConfiguration<PaymentDiscrepancy>
{
    public void Configure(EntityTypeBuilder<PaymentDiscrepancy> builder)
    {
        builder.ToTable("PaymentDiscrepancy");

        builder.HasKey(d => d.PaymentDiscrepancyId);
        builder.Property(d => d.Kind).HasMaxLength(50).IsRequired();
        builder.Property(d => d.StripeObjectId).HasMaxLength(255);
        builder.Property(d => d.Detail).HasMaxLength(2000).IsRequired();
        builder.Property(d => d.DetectedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");

        // Open discrepancies are listed for admin review.
        builder.HasIndex(d => d.DetectedAtUtc).HasFilter("[ResolvedAtUtc] IS NULL")
            .HasDatabaseName("IX_PaymentDiscrepancy_Open");
        builder.HasIndex(d => d.OrderId).HasDatabaseName("IX_PaymentDiscrepancy_OrderId");

        builder.HasOne(d => d.Order)
            .WithMany()
            .HasForeignKey(d => d.OrderId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
