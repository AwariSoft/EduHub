using EduHub.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduHub.Data.Configurations;

// Delete behaviour follows physical-model §3: only CartItem→Cart cascades; order history and coupons are never cascaded away.
public class CartConfiguration : IEntityTypeConfiguration<Cart>
{
    public void Configure(EntityTypeBuilder<Cart> builder)
    {
        builder.ToTable("Cart");
        builder.HasKey(c => c.CartId);
        builder.Property(c => c.CouponCode).HasMaxLength(32);
        builder.Property(c => c.UpdatedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");

        // One cart per student.
        builder.HasIndex(c => c.StudentId).IsUnique().HasDatabaseName("UX_Cart_StudentId");
        builder.HasOne(c => c.Student)
            .WithMany()
            .HasForeignKey(c => c.StudentId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public class CartItemConfiguration : IEntityTypeConfiguration<CartItem>
{
    public void Configure(EntityTypeBuilder<CartItem> builder)
    {
        builder.ToTable("CartItem");
        builder.HasKey(i => i.CartItemId);
        builder.Property(i => i.AddedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");

        // A course appears at most once in a cart.
        builder.HasIndex(i => new { i.CartId, i.CourseId }).IsUnique().HasDatabaseName("UX_CartItem_Cart_Course");
        builder.HasIndex(i => i.CourseId).HasDatabaseName("IX_CartItem_CourseId");

        builder.HasOne(i => i.Cart)
            .WithMany(c => c.Items)
            .HasForeignKey(i => i.CartId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(i => i.Course)
            .WithMany()
            .HasForeignKey(i => i.CourseId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public class CouponConfiguration : IEntityTypeConfiguration<Coupon>
{
    public void Configure(EntityTypeBuilder<Coupon> builder)
    {
        builder.ToTable("Coupon", t =>
        {
            t.HasCheckConstraint("CK_Coupon_DiscountPercent", "[DiscountPercent] > 0 AND [DiscountPercent] <= 100");
            t.HasCheckConstraint("CK_Coupon_Scope", "[Scope] IN (0,1)");
            t.HasCheckConstraint("CK_Coupon_Scope_Course",
                "([Scope] = 0 AND [CourseId] IS NULL) OR ([Scope] = 1 AND [CourseId] IS NOT NULL)");
            t.HasCheckConstraint("CK_Coupon_Dates", "[EndDateUtc] >= [StartDateUtc]");
            t.HasCheckConstraint("CK_Coupon_UsageLimit", "[UsageLimit] IS NULL OR [UsageLimit] >= 1");
            t.HasCheckConstraint("CK_Coupon_UsedCount", "[UsedCount] >= 0");
            t.HasCheckConstraint("CK_Coupon_ReservedCount", "[ReservedCount] >= 0");
            // Reservations and uses together can never exceed the limit (guards concurrent checkouts).
            t.HasCheckConstraint("CK_Coupon_Usage_Within_Limit",
                "[UsageLimit] IS NULL OR [UsedCount] + [ReservedCount] <= [UsageLimit]");
        });

        builder.HasKey(c => c.CouponId);
        builder.Property(c => c.Code).HasMaxLength(32).IsRequired();
        builder.Property(c => c.DiscountPercent).HasPrecision(5, 2).IsRequired();
        builder.Property(c => c.Scope).HasConversion<byte>().IsRequired();
        builder.Property(c => c.RowVersion).IsRowVersion();

        builder.HasIndex(c => c.Code).IsUnique().HasDatabaseName("UX_Coupon_Code");
        builder.HasIndex(c => c.CourseId).HasDatabaseName("IX_Coupon_CourseId");

        builder.HasOne(c => c.Course)
            .WithMany()
            .HasForeignKey(c => c.CourseId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public class PromotionConfiguration : IEntityTypeConfiguration<Promotion>
{
    public void Configure(EntityTypeBuilder<Promotion> builder)
    {
        builder.ToTable("Promotion", t =>
        {
            t.HasCheckConstraint("CK_Promotion_DiscountPercent", "[DiscountPercent] > 0 AND [DiscountPercent] <= 100");
            t.HasCheckConstraint("CK_Promotion_Dates", "[EndDateUtc] >= [StartDateUtc]");
        });

        builder.HasKey(p => p.PromotionId);
        builder.Property(p => p.Code).HasMaxLength(32).IsRequired();
        builder.Property(p => p.Name).HasMaxLength(256).IsRequired();
        builder.Property(p => p.DiscountPercent).HasPrecision(5, 2).IsRequired();

        builder.HasIndex(p => p.Code).IsUnique().HasDatabaseName("UX_Promotion_Code");
        // Serves the active-window lookup used at pricing time.
        builder.HasIndex(p => new { p.StartDateUtc, p.EndDateUtc, p.IsActive })
            .IncludeProperties(p => p.Code)
            .HasDatabaseName("IX_Promotion_Active");

        builder.HasOne(p => p.Course)
            .WithMany()
            .HasForeignKey(p => p.CourseId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Order", t =>
        {
            t.HasCheckConstraint("CK_Order_Status", "[Status] IN (0,1,2,3,4)");
            t.HasCheckConstraint("CK_Order_Totals_Nonneg",
                "[ListTotal] >= 0 AND [DiscountTotal] >= 0 AND [Total] >= 0");
            t.HasCheckConstraint("CK_Order_Commission_Percent", "[CommissionPercent] >= 0 AND [CommissionPercent] <= 100");
            t.HasCheckConstraint("CK_Order_Refunded_Range", "[RefundedTotal] >= 0 AND [RefundedTotal] <= [Total]");
        });

        builder.HasKey(o => o.OrderId);
        builder.Property(o => o.ReceiptNumber).HasMaxLength(32).IsRequired();
        builder.Property(o => o.Status).HasConversion<byte>().IsRequired();
        builder.Property(o => o.ListTotal).HasPrecision(19, 4).IsRequired();
        builder.Property(o => o.DiscountTotal).HasPrecision(19, 4).IsRequired();
        builder.Property(o => o.Total).HasPrecision(19, 4).IsRequired();
        builder.Property(o => o.CouponCode).HasMaxLength(32);
        builder.Property(o => o.Currency).HasMaxLength(3).IsRequired();
        builder.Property(o => o.CommissionPercent).HasPrecision(5, 2).IsRequired();
        builder.Property(o => o.StripeSessionId).HasMaxLength(255);
        builder.Property(o => o.StripePaymentIntentId).HasMaxLength(255);
        builder.Property(o => o.RefundedTotal).HasPrecision(19, 4).IsRequired();
        builder.Property(o => o.CreatedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(o => o.RowVersion).IsRowVersion();

        builder.HasIndex(o => o.ReceiptNumber).IsUnique().HasDatabaseName("UX_Order_ReceiptNumber");
        builder.HasIndex(o => new { o.StudentId, o.Status }).HasDatabaseName("IX_Order_Student_Status");
        builder.HasIndex(o => o.PaidAtUtc).HasDatabaseName("IX_Order_PaidAt");
        builder.HasIndex(o => o.CouponCode).HasDatabaseName("IX_Order_CouponCode");
        // Idempotency: a Stripe session or payment intent maps to at most one order.
        builder.HasIndex(o => o.StripeSessionId).IsUnique().HasFilter("[StripeSessionId] IS NOT NULL")
            .HasDatabaseName("UX_Order_StripeSessionId");
        builder.HasIndex(o => o.StripePaymentIntentId).IsUnique().HasFilter("[StripePaymentIntentId] IS NOT NULL")
            .HasDatabaseName("UX_Order_StripePaymentIntentId");
        // At most one open checkout per student (plan §8); checkout must reuse or expire an existing Pending order.
        builder.HasIndex(o => o.StudentId).IsUnique().HasFilter("[Status] = 0")
            .HasDatabaseName("UX_Order_Student_Pending");

        builder.HasOne(o => o.Student)
            .WithMany()
            .HasForeignKey(o => o.StudentId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("OrderItem", t =>
        {
            t.HasCheckConstraint("CK_OrderItem_Amounts_Nonneg",
                "[ListPrice] >= 0 AND [DiscountApplied] >= 0 AND [PricePaid] >= 0");
            t.HasCheckConstraint("CK_OrderItem_Commission_Percent",
                "[CommissionPercent] >= 0 AND [CommissionPercent] <= 100");
            // Fee and earning always partition the amount paid (BR-20).
            t.HasCheckConstraint("CK_OrderItem_Split", "[PlatformFee] >= 0 AND [InstructorEarning] >= 0 AND [PlatformFee] + [InstructorEarning] = [PricePaid]");
        });

        builder.HasKey(i => i.OrderItemId);
        builder.Property(i => i.CourseTitle).HasMaxLength(256).IsRequired();
        builder.Property(i => i.ListPrice).HasPrecision(19, 4).IsRequired();
        builder.Property(i => i.DiscountApplied).HasPrecision(19, 4).IsRequired();
        builder.Property(i => i.PricePaid).HasPrecision(19, 4).IsRequired();
        builder.Property(i => i.CommissionPercent).HasPrecision(5, 2).IsRequired();
        builder.Property(i => i.PlatformFee).HasPrecision(19, 4).IsRequired();
        builder.Property(i => i.InstructorEarning).HasPrecision(19, 4).IsRequired();

        builder.HasIndex(i => new { i.OrderId, i.LineNumber }).IsUnique().HasDatabaseName("UX_OrderItem_Order_Line");
        builder.HasIndex(i => i.CourseId).HasDatabaseName("IX_OrderItem_CourseId");
        builder.HasIndex(i => i.InstructorProfileId).HasDatabaseName("IX_OrderItem_InstructorProfileId");

        builder.HasOne(i => i.Order)
            .WithMany(o => o.Items)
            .HasForeignKey(i => i.OrderId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(i => i.Course)
            .WithMany()
            .HasForeignKey(i => i.CourseId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(i => i.InstructorProfile)
            .WithMany()
            .HasForeignKey(i => i.InstructorProfileId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
