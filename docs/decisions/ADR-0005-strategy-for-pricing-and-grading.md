# ADR-0005 — Strategy pattern for pricing (and question grading)

- **Status:** Proposed
- **Requirements:** FR-PAY-02..04, NFR-ARCH-04, FR-QUIZ-04

## Context
Price depends on instructor discount, platform promotion and coupon; the PDF mandates Strategy for this. Order and stacking are open (Q-06).

## Decision
`IPricingStrategy` (`Order`, `Apply`) with four ordered strategies composed by a pure `PricingEngine`: base, instructor discount, promotion, coupon. Result clamped at 0. Each strategy returns a labelled line used on the receipt. `IQuestionGrader` per question type follows the same shape.

## Alternatives
- One `if` chain in `OrderService`: shorter now, contradicts the mandate, harder to test.
- Stripe-side coupons: splits pricing logic between two systems.

## Consequences
- New discount types are new classes. The engine is unit-testable without a database.
- The stacking order is a proposal; changing it means changing the `Order` values.
