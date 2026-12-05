using EduHub.Data.Entities;

namespace EduHub.Services.Commerce.Pricing;

/// <summary>Applies the single best active promotion for the course (site-wide or course-specific).</summary>
public sealed class PromotionStrategy : IPricingStrategy
{
    public int Order => 30;

    public PricingLine? Apply(PricingContext context, decimal runningPrice)
    {
        var best = context.ActivePromotions
            .Where(p => p.CourseId is null || p.CourseId == context.CourseId)
            .OrderByDescending(p => p.DiscountPercent)
            .ThenBy(p => p.PromotionId)
            .FirstOrDefault();

        return best is null
            ? null
            : new PricingLine(best.Name, PercentMath.Of(runningPrice, best.DiscountPercent, context.Currency));
    }
}

/// <summary>Applies the cart's coupon after promotions. Eligibility is checked by CouponValidator; scope is re-checked here.</summary>
public sealed class CouponStrategy : IPricingStrategy
{
    public int Order => 40;

    public PricingLine? Apply(PricingContext context, decimal runningPrice)
    {
        var coupon = context.Coupon;
        if (coupon is null)
            return null;
        if (coupon.Scope == CouponScope.PerCourse && coupon.CourseId != context.CourseId)
            return null;

        return new PricingLine($"Coupon {coupon.Code}", PercentMath.Of(runningPrice, coupon.DiscountPercent, context.Currency));
    }
}

internal static class PercentMath
{
    // Each discount line is rounded to the currency minor unit, so line amounts add up exactly to the total.
    public static decimal Of(decimal amount, decimal percent, string currency) =>
        CurrencyRules.Round(amount * percent / 100m, currency);
}
