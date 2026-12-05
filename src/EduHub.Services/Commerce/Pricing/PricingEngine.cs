using EduHub.Data.Entities;

namespace EduHub.Services.Commerce.Pricing;

/// <summary>One discount step. Amount is a positive discount in currency units.</summary>
public sealed record PricingLine(string Name, decimal Amount);

/// <summary>Inputs for pricing one course line. Coupon and promotions must already be validated.</summary>
public sealed record PricingContext(
    int CourseId,
    decimal ListPrice,
    IReadOnlyList<Promotion> ActivePromotions,
    Coupon? Coupon,
    string Currency = CurrencyRules.DefaultCurrency);

public sealed record PriceBreakdown(
    decimal ListPrice,
    decimal DiscountTotal,
    decimal FinalPrice,
    IReadOnlyList<PricingLine> Lines);

/// <summary>A discount rule (ADR-0005). Lower Order runs first; each strategy sees the running price.</summary>
public interface IPricingStrategy
{
    int Order { get; }
    PricingLine? Apply(PricingContext context, decimal runningPrice);
}

/// <summary>Pure calculation: no I/O and no clock, so it is unit-testable without a database.</summary>
public sealed class PricingEngine
{
    private readonly IReadOnlyList<IPricingStrategy> _strategies;

    public PricingEngine(IEnumerable<IPricingStrategy> strategies)
    {
        _strategies = strategies.OrderBy(s => s.Order).ToList();

        var duplicate = _strategies.GroupBy(s => s.Order).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
            throw new InvalidOperationException($"Pricing strategies share order {duplicate.Key}.");
    }

    public PriceBreakdown Price(PricingContext context)
    {
        var running = context.ListPrice;
        var lines = new List<PricingLine>();

        foreach (var strategy in _strategies)
        {
            var line = strategy.Apply(context, running);
            if (line is null)
                continue;

            // Clamp so the running price never goes below zero (BR-06).
            var amount = Math.Min(Math.Max(line.Amount, 0m), running);
            if (amount == 0m)
                continue;

            lines.Add(line with { Amount = amount });
            running -= amount;
        }

        return new PriceBreakdown(context.ListPrice, context.ListPrice - running, running, lines);
    }
}
