namespace EduHub.Data.Entities;

public enum OrderStatus : byte
{
    Pending = 0,
    Paid = 1,
    Expired = 2,
    Refunded = 3,
    PartiallyRefunded = 4
}

public enum CouponScope : byte
{
    SiteWide = 0,
    PerCourse = 1
}

/// <summary>A student's cart. One per student.</summary>
public class Cart
{
    public int CartId { get; set; }
    public int StudentId { get; set; }
    public StudentProfile Student { get; set; } = null!;
    /// <summary>Normalised (uppercase) code of the single coupon applied to this cart, if any.</summary>
    public string? CouponCode { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public List<CartItem> Items { get; set; } = [];
}

/// <summary>A course in a cart. At most one row per cart and course.</summary>
public class CartItem
{
    public int CartItemId { get; set; }
    public int CartId { get; set; }
    public Cart Cart { get; set; } = null!;
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public DateTime AddedAtUtc { get; set; }
}

/// <summary>A discount code. Percent-only; a PerCourse coupon applies only to its CourseId.</summary>
public class Coupon
{
    public int CouponId { get; set; }
    /// <summary>Normalised (uppercase, trimmed).</summary>
    public string Code { get; set; } = string.Empty;
    public decimal DiscountPercent { get; set; }
    public CouponScope Scope { get; set; }
    public int? CourseId { get; set; }
    public Course? Course { get; set; }
    public DateTime StartDateUtc { get; set; }
    public DateTime EndDateUtc { get; set; }
    public int? UsageLimit { get; set; }
    public int UsedCount { get; set; }
    /// <summary>Seats held by open checkout sessions. Converted to UsedCount on fulfilment or released on expiry.</summary>
    public int ReservedCount { get; set; }
    public bool IsActive { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>A site-wide or per-course percent promotion. Applied automatically, never entered by the student.</summary>
public class Promotion
{
    public int PromotionId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal DiscountPercent { get; set; }
    /// <summary>Null means the promotion applies site-wide.</summary>
    public int? CourseId { get; set; }
    public Course? Course { get; set; }
    public DateTime StartDateUtc { get; set; }
    public DateTime EndDateUtc { get; set; }
    public bool IsActive { get; set; }
}

/// <summary>
/// A checkout record. Prices and commission are snapshots taken at order creation and are never updated.
/// Refunds are recorded in the append-only OrderRefund ledger; RefundedTotal is a cache of that ledger.
/// </summary>
public class Order
{
    public int OrderId { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;
    public int StudentId { get; set; }
    public StudentProfile Student { get; set; } = null!;
    public OrderStatus Status { get; set; }
    public decimal ListTotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal Total { get; set; }
    public string? CouponCode { get; set; }
    /// <summary>ISO 4217 code, snapshotted from Commerce:Currency at order creation.</summary>
    public string Currency { get; set; } = string.Empty;
    /// <summary>Platform commission percent snapshotted at order creation (BR-20).</summary>
    public decimal CommissionPercent { get; set; }
    public string? StripeSessionId { get; set; }
    public string? StripePaymentIntentId { get; set; }
    /// <summary>Mirrors the Stripe Checkout session expiry.</summary>
    public DateTime? ExpiresAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? PaidAtUtc { get; set; }
    public decimal RefundedTotal { get; set; }
    public DateTime? RefundedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public List<OrderItem> Items { get; set; } = [];
}

/// <summary>One course line of an order. Title, prices and commission are frozen at order time.</summary>
public class OrderItem
{
    public int OrderItemId { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int LineNumber { get; set; }
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public string CourseTitle { get; set; } = string.Empty;
    public decimal ListPrice { get; set; }
    public decimal DiscountApplied { get; set; }
    public decimal PricePaid { get; set; }
    public int InstructorProfileId { get; set; }
    public InstructorProfile InstructorProfile { get; set; } = null!;
    /// <summary>Commission percent snapshot for this line (BR-20).</summary>
    public decimal CommissionPercent { get; set; }
    /// <summary>PricePaid × CommissionPercent, rounded to the currency minor unit.</summary>
    public decimal PlatformFee { get; set; }
    /// <summary>PricePaid − PlatformFee.</summary>
    public decimal InstructorEarning { get; set; }
}
