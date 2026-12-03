# Stripe Checkout (test mode): FINAL implementation plan

Supersedes the first plan and the revision-2 delta. The layering, two-transaction checkout, webhook inbox, status endpoint, secrets and `sk_test_`/`rk_test_` startup guard from plan 1 are unchanged unless stated. Nothing is implemented, installed, migrated or applied. All O1-O7 decisions are resolved (section 1).

## 1. Approved decisions (record in docs on implementation)
| Id | Decision | Doc updates |
|---|---|---|
| O1 / Q-04 | `Commerce:CommissionPercent` = 20 (configurable; instructor earns 80%). Snapshotted per order and item, immutable. Checkout is no longer blocked. | Q-04 and PROJECT_STATUS blocker removed |
| O2 / Q-05, BR-21 | A confirmed **full** refund revokes access granted by that order only. Learning history and audit records are kept. Partial refunds never auto-revoke. | BR-21 amended |
| O3 | W4-O1 = optional admin refunds, W4-01 = certificates. No renumbering. | ADR-0009 amendment 3 says "W4-O1" |
| O4 / Q-09, ADR-0009 | Accepted, with the five amendments and the safeguards below. | ADR status Accepted; the Consequences line becomes "refund reconciliation included; refund initiation (admin UI) deferred to W4-O1" |
| O5 | Install `Stripe.net` in `EduHub.Services` only after checking version compatibility (net10, pinned API version) and `dotnet list package --vulnerable`. | |
| O6 | Stripe test-mode API calls and Stripe CLI only. No live keys, payments or paid resources. | |
| O7 | Migration generation and SQL review are allowed. **Applying to any database needs separate approval.** | |
| D1 / Q-22 | `Commerce:Currency` (default USD), validated at startup; stored per order. No literal "USD" in code. | |

## 2. Core design (one shared fulfilment path)
A single `PaymentSettlementService` method set is used by the webhook **and** the reconciliation worker, so a missed event, a retried event and an out-of-order event converge:
`FulfilAsync(sessionId)`, `ExpireAsync(sessionId)`, `ApplyRefundAsync(refund)`.

**Order-level idempotency (not just event ids).** Fulfilment is a conditional state transition: `UPDATE [Order] SET Status=Paid, PaidAtUtc=@now, StripePaymentIntentId=@pi WHERE OrderId=@id AND Status IN (Pending, Expired)`. Only the caller that affects 1 row creates enrollments, consumes the coupon and writes earnings. Others see 0 rows and return success. Backing constraints: filtered unique `Order.StripeSessionId`, filtered unique `Order.StripePaymentIntentId`, unique `UX_Enrollment_StudentId_CourseId`, unique `CouponReservation.OrderId`. `StripeEvent.EventId` (unique) is only an inbox and dedupe record.

**Webhook transaction and ack rules.** Verify the signature first (400 on failure, before any DB access). Then in one DB transaction: insert `StripeEvent`, run the handler, commit. A duplicate-key on `EventId` means a committed earlier run, so return 200. **Any exception rolls back everything, including the `StripeEvent` row, and returns 500**, so Stripe retries and an unprocessed event is never acknowledged. Business anomalies (mismatch, unknown order) are persisted (below) and return 200 because they were processed. If persisting the anomaly fails, 500. No Stripe network call inside the transaction.

**Out-of-order and concurrent events**
- `expired` after `completed`: no-op (Expire only moves Pending to Expired).
- `completed` after `expired` (late payment): payment was collected, so fulfil from Expired and honour it. Coupon consumption follows D6.
- `charge.refunded` / `refund.updated` before the order is Paid or matched: store `StripeEvent` as `Deferred`, return 200, and the reconciliation worker retries it once the order is Paid. Never guess the order from client data; match by `PaymentIntentId`.
- Concurrent duplicates block on the unique index and then return 200. The test suite includes a concurrent-pair test.

**API version.** Create the webhook endpoint (or the test setup) with `ApiVersion = StripeConfiguration.ApiVersion` of the installed SDK. Keep `throwOnApiVersionMismatch: true` (the default). A mismatch returns 400, is logged and is visible, never silently processed. If the Stripe CLI cannot match the pinned version locally, the only escape is `Stripe:AllowApiVersionMismatch` (default false, Development only), with the justification written in the ADR and a startup warning. The first test-mode run must confirm deserialization of `checkout.session.*` and `charge.refunded`.

## 3. Money, currency, amounts
- `CurrencyRules` (Services): minor-unit exponent map, minimum-charge map (USD 0.50), single conversion point. Unsupported currency fails startup.
- Totals: `0 < Total < minimum` is rejected at checkout with a message and the cart is kept. `Total = 0` uses the existing free Paid-order path (no Stripe). Zero-price lines are omitted from the session; the session total must equal `Order.Total`. A Stripe amount error leaves the order Expired with the cart intact.
- Round each line to the currency minor unit before summing (fix `Strategies.cs:44`, which rounds to 4 decimals).
- Fulfil only if session id, `metadata.orderId`, `amount_total` (minor units) and `currency` all match the order and `payment_status = paid`. Otherwise no fulfilment; the anomaly is persisted in `PaymentDiscrepancy` (below), the order is flagged and the response is 200.
- Session: `expires_at` = now + 31 min (Stripe minimum is 30; the extra minute covers clock skew), mirrored in `Order.ExpiresAtUtc` [Note 2026-11-29 (L3): the 31 minutes run from order creation; the session is created moments later, so its actual window is about 30.5 minutes, recorded in `Order.ExpiresAtUtc`]; `payment_method_types: card` only, which keeps delayed methods out of scope. Handle `async_payment_succeeded` (fulfil), `async_payment_failed` and `expired` (expire) for safety. `completed` with `unpaid` does nothing.

## 4. Commission and earnings (immutable snapshots + refund ledger)
- At order creation (Pending) write once: `Order.Currency`, `Order.CommissionPercent`; `OrderItem.InstructorProfileId`, `CommissionPercent`, `PlatformFee` (rounded to minor unit), `InstructorEarning` = `PricePaid` - `PlatformFee`; CHECK `PlatformFee + InstructorEarning = PricePaid`. Existing `ListPrice`, `DiscountApplied`, `PricePaid`, `CouponCode` stay. Snapshots are never updated, not by refunds and not by setting changes.
- Refunds go to an **append-only ledger**, never over the snapshots:
  - `OrderRefund(Id, OrderId, StripeRefundId unique, Amount, Currency, Status, StripeCreatedAtUtc, RecordedAtUtc)`
  - `OrderItemRefund(OrderRefundId, OrderItemId, Amount, PlatformFeeReversed, InstructorEarningReversed)`: the refund is allocated across items proportionally to `PricePaid`, with the rounding remainder on the last item, and the reversal split uses the item's snapshot percent.
  - `Order.RefundedTotal` (CHECK `0 <= RefundedTotal <= Total`) and `RefundedAtUtc` are a cache recomputed from the ledger inside the same transaction. `OrderStatus`: add `PartiallyRefunded`; `Refunded` when `RefundedTotal = Total`.
  - Net revenue = sum(`PricePaid`) - sum(`OrderItemRefund.Amount`); instructor net earnings = sum(`InstructorEarning`) - sum(`InstructorEarningReversed`). A unit test asserts the sums remain consistent after partial, repeated and full refunds.
- A refund greater than the remaining balance or in a different currency is persisted as a `PaymentDiscrepancy` and is not applied.

## 5. Refund access revocation (O2)
- Add `Enrollment.OrderId` (nullable FK, NoAction), plus `RevokedAtUtc` and `RevokedReason`, and an enrollment status value for revoked (inspect the existing `EnrollmentStatus` before choosing; do not delete rows).
- Fulfilment sets `Enrollment.OrderId` on the enrollments it creates. If the student already has an enrollment for that course (free or from another order), it is left as is and not linked to this order, so it is never revoked by this order's refund.
- On a confirmed **full** refund only: revoke enrollments where `OrderId = thisOrder` and status is not already revoked. Progress, completion, reviews and audit rows stay. Log and write an audit entry. Partial refunds: no revocation. Re-purchase after revocation reactivates the same row (unique index) and relinks `OrderId`.
- Playback and enrollment checks must treat the revoked status as no access (verify the existing enrollment checks; list the call sites in the first implementation task).

## 6. Coupon reservations with expiry (replaces the earlier D6)
- New `CouponReservation(Id, OrderId unique, CouponId, Status [Active, Consumed, Released], ExpiresAtUtc, IsOverLimit bit)`; `Coupon.ReservedCount` (CHECK >= 0).
- Checkout (inside the order-creation transaction): one atomic statement `UPDATE Coupon SET ReservedCount = ReservedCount + 1 WHERE CouponId=@id AND (UsageLimit IS NULL OR UsedCount + ReservedCount < UsageLimit)`. 0 rows means the coupon is exhausted: reject checkout, cart kept. Reservation `ExpiresAtUtc` = session expiry.
- Fulfilment: if the reservation is Active, move `ReservedCount` to `UsedCount` atomically (Consumed). If it was Released or Expired (late payment), the payment is already collected, so **honour the order**, increment `UsedCount`, and set `IsOverLimit` if it now exceeds the limit. `UsedCount` has no upper CHECK; the flag and a warning log make the exception visible.
- Release (Active to Released, `ReservedCount - 1`) on `expired`, `async_payment_failed`, a failed session creation, and by reconciliation for any Active reservation past `ExpiresAtUtc`. All releases are conditional updates, so they are idempotent.

## 7. Reconciliation worker and discrepancy persistence
- `PaymentReconciliationWorker : BackgroundService`, gated by `Commerce:ReconciliationEnabled` (like `Media:WorkerEnabled`; disabled in tests), every 5 min. Work set: Pending orders past `ExpiresAtUtc + 5 min`, Deferred events, orders flagged by a discrepancy that are older than a threshold. It retrieves the session from Stripe (test key only), then calls the same `FulfilAsync` / `ExpireAsync` / coupon release.
- `PaymentDiscrepancy(Id, OrderId null, StripeEventId null, Kind [AmountMismatch, CurrencyMismatch, SessionMismatch, UnknownOrder, RefundOverBalance], ExpectedMinor, ActualMinor, Currency, DetectedAtUtc, ResolvedAtUtc null)`. An admin UI is out of scope; persisted rows and warning logs are the deliverable.

## 8. Schema (one migration; generate and review SQL only, no apply)
- `Order`: `StripeSessionId`, `StripePaymentIntentId`, `Currency`, `ExpiresAtUtc`, `CommissionPercent`, `RefundedTotal`, `RefundedAtUtc`; filtered unique indexes (session, payment intent, one Pending per student); CHECKs (Paid requires `PaidAtUtc`, refund range, status 0..4 incl. PartiallyRefunded).
- `OrderItem`: `InstructorProfileId`, `CommissionPercent`, `PlatformFee`, `InstructorEarning`.
- `Enrollment`: `OrderId`, `RevokedAtUtc`, `RevokedReason`, status value.
- `Coupon`: `ReservedCount`.
- New tables: `StripeEvent` (unique `EventId`, `Type`, `OrderId`, `Status [Processed, Deferred]`, `ReceivedAtUtc`), `OrderRefund`, `OrderItemRefund`, `CouponReservation`, `PaymentDiscrepancy`.
- Existing dev rows get defaults (`Currency` 'USD' for legacy rows, documented). The review file goes in `docs/database/migrations/`.

## 9. Code and UI (existing Razor/Bootstrap system; thin controllers)
- Data: entity and configuration changes above. Services: `IPaymentGateway` / `StripePaymentGateway` (the only Stripe.net reference), `PaymentSettlementService`, `CurrencyRules`, `CommerceOptions` (`ValidateOnStart`), `PaymentReconciliationWorker`; fix `OrderService.PlaceOrderAsync` so the cart and coupon are **cleared only when Paid** (FR-PAY-09), create the order and session as two transactions, and publish events after the outer commit.
- Web (student area, `StudentOnly`, antiforgery on all POSTs, ownership 404): `CartController` (`/cart`), `CheckoutController` (POST, 303 to Stripe, `/checkout/success`, `/checkout/cancel`), `OrdersController` (`/orders` paged history, `/orders/{receipt}` printable receipt incl. refund status, `/orders/{receipt}/status` JSON). Webhook endpoint `POST /webhooks/stripe`: anonymous, antiforgery-exempt, raw body with a size cap, not under the `auth` rate-limit policy. Polling JS in its own file, with loading, timeout and failure states, a live region, and `_Alert` / `_EmptyState` / `_LoadingState` / `_FlashMessages`. Add-to-cart on the course page; enable the sidebar routes. Write the missing-screens design note (`docs/design/missing-screens.md`) before building views.

## 10. Implementation slices (one bounded slice per session, build and tests green before the next)
1. Docs: Q-04 (20%), Q-05/BR-21 (revocation), Q-09, ADR-0009 Accepted with amendments, `PROJECT_STATUS`. Inspect `EnrollmentStatus` and the playback and enrollment checks.
2. Data: entities, configurations, migration generated and SQL reviewed (not applied).
3. Services: `CurrencyRules`, rounding fix, commission snapshots, coupon reservation, `OrderService` changes, with unit and integration tests.
4. Gateway and settlement: install `Stripe.net` (after the compatibility and vulnerability check), `StripePaymentGateway`, `PaymentSettlementService`, webhook controller, `FakePaymentGateway` tests.
5. Refund ledger and revocation, reconciliation worker, discrepancies.
6. UI: design note, cart, checkout, orders, receipt, status polling; Razor render tests, then Playwright at 390/768/1440 (needs an approved database).
7. Test-mode walkthrough with the Stripe CLI (needs user-secrets keys and an approved dev database).

## 11. Tests (xUnit; throwaway LocalDB; fake gateway; HMAC computed locally)
- Webhook security: valid, wrong secret, stale timestamp, tampered body, missing header, oversize body; no DB access on a bad signature; API-version mismatch returns 400.
- Idempotency and concurrency: duplicate event; concurrent same-event pair; two different events for one order (completed + async_succeeded) fulfil once; completed-after-expired honoured; expired-after-completed no-op; refund-before-paid deferred then applied; DB failure mid-handler returns 500 and leaves no `StripeEvent` row (retry succeeds).
- Amounts and currency: amount mismatch, currency mismatch, session or metadata mismatch each persist a `PaymentDiscrepancy` and do not fulfil; below minimum rejected; zero total free path; session total equals order; line rounding.
- Coupon: reservation exhausts at the limit; expiry releases; concurrent checkouts yield one reservation; late payment honoured with `IsOverLimit`; the release is idempotent.
- Commission and refunds: 20/80 split sums to price; snapshots unchanged after a setting change; partial, repeated and full refund keep net revenue and instructor earnings consistent; refund over balance flagged; replayed refund counted once; full refund revokes only this order's enrollments and keeps progress; partial does not revoke; independently acquired enrollment survives; re-purchase reactivates.
- UI: ownership 404s, antiforgery on POSTs, empty, error, success and polling states render; cart kept on failure and cleared only when Paid.
- Reconciliation: fulfils a missed paid event, expires a missed expiry, releases coupons, retries deferred refunds.

## 12. Remaining blockers (genuine only)
1. **Stripe test keys**: the user must put `sk_test_...` and the webhook signing secret in user-secrets, and have the Stripe CLI installed, for slice 7 only. Slices 1-6 do not need them.
2. **Database application approval** for the generated migration (and the earlier unapplied migrations), needed for the Playwright and CLI walkthrough only.
3. Not blockers, but unverified until implementation: Stripe's real minimum for your account's settlement currency (only USD 0.50 is documented); the actual webhook API version versus the SDK's pinned version; Checkout behaviour with omitted zero-price lines.
