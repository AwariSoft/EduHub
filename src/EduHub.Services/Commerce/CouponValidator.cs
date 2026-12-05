using EduHub.Data.Entities;

namespace EduHub.Services.Commerce;

public sealed record CouponCheck(Coupon? Coupon, string? Error);

public static class CouponValidator
{
    /// <summary>Codes are stored uppercase and trimmed. Returns null for blank input.</summary>
    public static string? Normalize(string? code) =>
        string.IsNullOrWhiteSpace(code) ? null : code.Trim().ToUpperInvariant();

    /// <summary>Returns the coupon when it can be used now for this cart; otherwise a student-facing reason.</summary>
    public static CouponCheck Validate(Coupon? coupon, IReadOnlyCollection<int> eligibleCourseIds, DateTime nowUtc)
    {
        if (coupon is null || !coupon.IsActive)
            return new CouponCheck(null, "This coupon code is not valid.");
        if (nowUtc < coupon.StartDateUtc)
            return new CouponCheck(null, "This coupon is not active yet.");
        if (nowUtc > coupon.EndDateUtc)
            return new CouponCheck(null, "This coupon has expired.");
        if (coupon.UsageLimit is int limit && coupon.UsedCount >= limit)
            return new CouponCheck(null, "This coupon has been fully used.");
        if (coupon.Scope == CouponScope.PerCourse
            && (coupon.CourseId is not int courseId || !eligibleCourseIds.Contains(courseId)))
            return new CouponCheck(null, "This coupon does not apply to any course in your cart.");

        return new CouponCheck(coupon, null);
    }
}
