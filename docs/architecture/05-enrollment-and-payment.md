# 05 — Enrollment and Payment Architecture

Requirements: FR-ENR-*, FR-CART-*, FR-PAY-*, BR-05..10, BR-20/21, NFR-SEC-02/08, NFR-AVL-02. ADR-0005 (Strategy), ADR-0009 (Stripe). Stripe flow assumes **Stripe Checkout** (Q-09, proposed).

## 1. Components

| Component | Layer | Role |
|---|---|---|
| `CartService` | Services/Commerce | Cart stored in the database per user (FR-CART-02). Rejects owned or duplicate courses (FR-CART-03). |
| `PricingEngine` + `IPricingStrategy` | Services/Commerce/Pricing | Computes the effective price (Strategy pattern, FR-PAY-04). |
| `OrderService` | Services/Commerce/Orders | Creates orders, marks them paid, grants enrollments. |
| `IPaymentGateway` / `StripePaymentGateway` | Services/Integrations | Creates Checkout sessions, parses and verifies webhooks. Only class that references `Stripe.net`. |
| `EnrollmentService` | Services/Learning | Free enrollment; idempotent `GrantAsync(student, course)`. |
| `StripeWebhookController` | Web | Thin: reads the raw body and signature header and calls `OrderService.HandleStripeEventAsync`. |

## 2. Pricing (Strategy)

Strategies run in a fixed order. Each receives the running price and returns the new price plus a line explaining the discount (for the receipt).

| Order | Strategy | Input |
|---|---|---|
| 10 | `BasePriceStrategy` | `Course.Price` |
| 20 | `InstructorDiscountStrategy` | `Course.DiscountPercent` or amount, optional end date |
| 30 | `PromotionStrategy` | active `Promotion` rows, site-wide or per course |
| 40 | `CouponStrategy` | the single coupon entered in the cart (BR-07) |

The result is clamped at 0 (BR-06). Order and stacking are **proposed** (Q-06). Adding a rule means adding a class and a DI registration; `PricingEngine` receives `IEnumerable<IPricingStrategy>` and sorts by `Order`. The engine is pure (no database), so it is unit-tested with plain objects.

## 3. Checkout sequence

```mermaid
sequenceDiagram
    participant S as Student browser
    participant C as CartController
    participant O as OrderService
    participant P as PricingEngine
    participant U as IUnitOfWork
    participant G as StripePaymentGateway
    participant X as Stripe
    participant H as StripeWebhookController
    S->>C: POST /cart/checkout
    C->>O: CreateOrderAsync(userId, couponCode)
    O->>P: price every cart item (server side)
    O->>U: Order(Pending) + OrderItems (price snapshots), SaveChanges
    O->>G: CreateCheckoutSession(order, success/cancel URLs)
    G->>X: create session (line items from OUR computed prices)
    X-->>G: session id + url
    O->>U: Order.StripeSessionId, SaveChanges
    C-->>S: redirect to Stripe
    S->>X: pays on Stripe hosted page
    X-->>H: POST checkout.session.completed (signed)
    H->>O: HandleStripeEventAsync(raw body, signature)
    O->>G: verify signature, parse event
    O->>U: BEGIN transaction
    O->>U: insert StripeEvent(eventId unique) - duplicate? stop
    O->>U: Order(Paid), Enrollments (unique per student+course), clear cart
    O->>U: COMMIT
    O-->>H: 200
    S->>C: GET /orders/{id}/status (success page polls until Paid)
```

### Key decisions
- **Amounts are never taken from the client.** Line items sent to Stripe are built from server-computed prices, using `price_data` per line, so coupons and promotions are EduHub's, not Stripe's (BR-09).
- **Enrollment is created only by the webhook**, not by the success redirect (FR-PAY-08). The success page shows "confirming payment" and polls `GET /orders/{id}/status` every 2 seconds for up to 30 seconds.
- **Idempotency:** `StripeEvent.EventId` unique index; enrollment unique index on `(StudentId, CourseId)`. A replayed event or a retried webhook is harmless (NFR-AVL-02, NFR-SEC-08).
- **One transaction** (`IUnitOfWork`) covers the `StripeEvent`, `Order`, `Enrollment` and cart changes (NFR-ARCH-03).
- **Free path:** a course whose effective price is 0 enrolls through `EnrollmentService` immediately with no order and no Stripe call (BR-10). A cart where the total is 0 after discounts creates a Paid order with zero total and enrolls directly.
- **Failure:** cancelled or failed payments leave the order `Pending`; a daily cleanup marks orders older than 24 hours `Expired`. No enrollment exists, the cart is kept (FR-PAY-09).
- **Receipts:** an HTML receipt page rendered from the order and its price snapshots, printable by the browser. No PDF is needed (FR-PAY-07).

## 4. Order data

```mermaid
stateDiagram-v2
    [*] --> Pending: checkout started
    Pending --> Paid: webhook confirmed
    Pending --> Expired: Stripe session expiry (31 min); reconciliation expires missed ones
    Paid --> PartiallyRefunded: confirmed partial refund (ledger; no access change)
    Paid --> Refunded: confirmed full refund (revokes this order's enrollments; BR-21)
    PartiallyRefunded --> Refunded: refunds total the order total```

`OrderItem` stores snapshots: `ListPrice`, `DiscountApplied`, `PricePaid`, `CommissionPercent`, `InstructorEarning`, so reports and earnings do not change when prices or commission change later (BR-20). Currency and commission percent are `PlatformSetting` values (Q-04, Q-22).

## 5. Test mode and local development
Stripe runs in test mode (A-05). Locally, the Stripe CLI forwards webhooks to `https://localhost:…/webhooks/stripe`. Keys are user-secrets.
