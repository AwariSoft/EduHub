using EduHub.Data.Entities;
using EduHub.Services.Commerce;
using EduHub.Services.Commerce.Pricing;
using Xunit;

namespace EduHub.Tests.Unit.Commerce;

public class PricingTests
{
    private static readonly DateTime Now = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);

    private static Promotion Promo(int id, decimal percent, int? courseId = null) => new()
    {
        PromotionId = id,
        Code = $"P{id}",
        Name = $"Promo {id}",
        DiscountPercent = percent,
        CourseId = courseId,
        StartDateUtc = Now.AddDays(-1),
        EndDateUtc = Now.AddDays(1),
        IsActive = true,
    };

    private static Coupon Coupon(decimal percent, CouponScope scope = CouponScope.SiteWide, int? courseId = null) => new()
    {
        CouponId = 1,
        Code = "SAVE",
        DiscountPercent = percent,
        Scope = scope,
        CourseId = courseId,
        StartDateUtc = Now.AddDays(-1),
        EndDateUtc = Now.AddDays(1),
        IsActive = true,
    };

    private static PricingEngine Engine() => new(new IPricingStrategy[] { new PromotionStrategy(), new CouponStrategy() });

    [Fact]
    public void No_promotion_or_coupon_leaves_list_price()
    {
        var b = Engine().Price(new PricingContext(1, 100m, [], null));

        Assert.Equal(100m, b.FinalPrice);
        Assert.Equal(0m, b.DiscountTotal);
        Assert.Empty(b.Lines);
    }

    [Fact]
    public void Best_promotion_wins_and_course_specific_promotion_is_ignored_for_other_courses()
    {
        var promos = new[] { Promo(1, 10m), Promo(2, 25m, courseId: 99), Promo(3, 15m) };

        var b = Engine().Price(new PricingContext(1, 100m, promos, null));

        Assert.Equal(85m, b.FinalPrice);
        Assert.Single(b.Lines);
    }

    [Fact]
    public void Coupon_stacks_sequentially_on_the_promotion_price()
    {
        // 100 -> 10% promo -> 90 -> 20% coupon of 90 = 18 -> 72
        var b = Engine().Price(new PricingContext(1, 100m, [Promo(1, 10m)], Coupon(20m)));

        Assert.Equal(72m, b.FinalPrice);
        Assert.Equal(28m, b.DiscountTotal);
        Assert.Equal(2, b.Lines.Count);
    }

    [Fact]
    public void Percent_rounds_each_line_to_currency_minor_unit()
    {
        // Discount 10 * 33.33333% = 3.333333 -> 3.33 (USD, 2 dp, approved rounding); final 6.67.
        var b = Engine().Price(new PricingContext(1, 10m, [], Coupon(33.33333m)));

        Assert.Equal(3.33m, b.DiscountTotal);
        Assert.Equal(6.67m, b.FinalPrice);
    }

    [Fact]
    public void Discount_is_clamped_so_price_never_goes_below_zero()
    {
        var strategy = new FixedAmountStrategy(order: 40, amount: 250m);
        var b = new PricingEngine([strategy]).Price(new PricingContext(1, 100m, [], null));

        Assert.Equal(0m, b.FinalPrice);
        Assert.Equal(100m, b.DiscountTotal);
    }

    [Fact]
    public void Negative_discount_from_a_strategy_is_ignored()
    {
        var b = new PricingEngine([new FixedAmountStrategy(40, -50m)]).Price(new PricingContext(1, 100m, [], null));

        Assert.Equal(100m, b.FinalPrice);
        Assert.Empty(b.Lines);
    }

    [Fact]
    public void Strategies_run_in_order_regardless_of_registration_order()
    {
        var engine = new PricingEngine([new CouponStrategy(), new PromotionStrategy()]);

        var b = engine.Price(new PricingContext(1, 100m, [Promo(1, 10m)], Coupon(20m)));

        Assert.Equal(72m, b.FinalPrice);
    }

    [Fact]
    public void Two_strategies_with_the_same_order_are_rejected()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new PricingEngine([new PromotionStrategy(), new PromotionStrategy()]));
    }

    [Fact]
    public void Per_course_coupon_is_not_applied_to_other_courses()
    {
        var b = Engine().Price(new PricingContext(5, 100m, [], Coupon(50m, CouponScope.PerCourse, courseId: 7)));

        Assert.Equal(100m, b.FinalPrice);
    }

    [Fact]
    public void Per_course_coupon_applies_to_its_course()
    {
        var b = Engine().Price(new PricingContext(7, 100m, [], Coupon(50m, CouponScope.PerCourse, courseId: 7)));

        Assert.Equal(50m, b.FinalPrice);
    }

    [Fact]
    public void Validator_accepts_an_active_coupon_inside_its_window()
    {
        var check = CouponValidator.Validate(Coupon(10m), [1], Now);

        Assert.Null(check.Error);
        Assert.NotNull(check.Coupon);
    }

    [Fact]
    public void Validator_rejects_missing_and_inactive_coupons()
    {
        Assert.Equal("This coupon code is not valid.", CouponValidator.Validate(null, [1], Now).Error);

        var inactive = Coupon(10m);
        inactive.IsActive = false;
        Assert.Equal("This coupon code is not valid.", CouponValidator.Validate(inactive, [1], Now).Error);
    }

    [Fact]
    public void Validator_rejects_coupons_outside_their_window()
    {
        var future = Coupon(10m);
        future.StartDateUtc = Now.AddDays(1);
        Assert.Equal("This coupon is not active yet.", CouponValidator.Validate(future, [1], Now).Error);

        var expired = Coupon(10m);
        expired.EndDateUtc = Now.AddDays(-1);
        Assert.Equal("This coupon has expired.", CouponValidator.Validate(expired, [1], Now).Error);
    }

    [Fact]
    public void Validator_rejects_exhausted_usage_limit()
    {
        var coupon = Coupon(10m);
        coupon.UsageLimit = 2;
        coupon.UsedCount = 2;

        Assert.Equal("This coupon has been fully used.", CouponValidator.Validate(coupon, [1], Now).Error);
    }

    [Fact]
    public void Validator_rejects_per_course_coupon_when_course_not_in_cart()
    {
        var coupon = Coupon(10m, CouponScope.PerCourse, courseId: 7);

        Assert.Equal("This coupon does not apply to any course in your cart.",
            CouponValidator.Validate(coupon, [1, 2], Now).Error);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData(" save20 ", "SAVE20")]
    public void Normalize_trims_and_uppercases(string? input, string? expected) =>
        Assert.Equal(expected, CouponValidator.Normalize(input));

    private sealed class FixedAmountStrategy(int order, decimal amount) : IPricingStrategy
    {
        public int Order { get; } = order;
        public PricingLine? Apply(PricingContext context, decimal runningPrice) => new("Fixed", amount);
    }
}
