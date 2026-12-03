namespace EduHub.Data.Entities;

public enum CouponReservationStatus : byte
{
    /// <summary>Seat held by an open checkout session.</summary>
    Held = 0,
    /// <summary>Converted to a coupon use when the order was paid.</summary>
    Consumed = 1,
    /// <summary>Released because the session expired or failed.</summary>
    Released = 2
}

/// <summary>Inbox of received Stripe webhook events. EventId uniqueness makes webhook processing idempotent.</summary>
public class StripeEvent
{
    public int StripeEventId { get; set; }
    /// <summary>Stripe's event id (evt_...).</summary>
    public string EventId { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public DateTime ReceivedAtUtc { get; set; }
    public DateTime? ProcessedAtUtc { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
}

/// <summary>An append-only refund ledger entry. Rows are never updated or deleted.</summary>
public class OrderRefund
{
    public int OrderRefundId { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    /// <summary>Stripe refund id (re_...). Unique, so a replayed refund event cannot be recorded twice.</summary>
    public string StripeRefundId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public List<OrderItemRefund> ItemRefunds { get; set; } = [];
}

/// <summary>Allocation of a refund amount to one order line. Used for reporting and earnings reversal.</summary>
public class OrderItemRefund
{
    public int OrderItemRefundId { get; set; }
    public int OrderRefundId { get; set; }
    public OrderRefund OrderRefund { get; set; } = null!;
    public int OrderItemId { get; set; }
    public OrderItem OrderItem { get; set; } = null!;
    public decimal Amount { get; set; }
    /// <summary>Share of the line's PlatformFee reversed by this refund. Snapshot columns on OrderItem are never changed.</summary>
    public decimal PlatformFeeReversed { get; set; }
    /// <summary>Share of the line's InstructorEarning reversed by this refund (Amount − PlatformFeeReversed).</summary>
    public decimal InstructorEarningReversed { get; set; }
}

/// <summary>A seat held against a coupon while a checkout session is open.</summary>
public class CouponReservation
{
    public int CouponReservationId { get; set; }
    public int CouponId { get; set; }
    public Coupon Coupon { get; set; } = null!;
    public int StudentId { get; set; }
    public StudentProfile Student { get; set; } = null!;
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public CouponReservationStatus Status { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>A mismatch between EduHub's records and Stripe found by reconciliation. Kept until resolved by an admin.</summary>
public class PaymentDiscrepancy
{
    public int PaymentDiscrepancyId { get; set; }
    public int? OrderId { get; set; }
    public Order? Order { get; set; }
    public string Kind { get; set; } = string.Empty;
    public string? StripeObjectId { get; set; }
    public string Detail { get; set; } = string.Empty;
    public DateTime DetectedAtUtc { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
}
