# Slice 5 payment recovery runbook

**Scope:** Stripe webhook, refund accounting and reconciliation (ADR-0009 amendments 11–19).
**Status:** Written for conditional acceptance for development. Final operational acceptance is still open (see [Remaining acceptance items](#remaining-acceptance-items)).
**Environment:** Test mode only. No live Stripe keys are used. Do not run any SQL in this document against a production database.

## 1. Components and where to look

| Component | Role | Evidence it leaves |
|---|---|---|
| `POST /webhooks/stripe` (`StripeWebhookController`) | Verifies signature, runs one transaction per delivery | HTTP response to Stripe; application log |
| `StripeEvent` (inbox) | Dedupe record per Stripe event id | Row exists only if the delivery committed |
| `PaymentDiscrepancy` | Review and recovery store for anomalies | Open rows (`ResolvedAtUtc IS NULL`) |
| `PaymentReconciliationWorker` | One pass at startup, then every 5 minutes. Steps: `ReleaseExpiredReservationsAsync`, `RecoverDeferredRefundsAsync`, `ReconcileRefundRequiredAsync` | Warning and error log lines (see §8) |
| `OrderRefund` / `OrderItemRefund` | Append-only refund ledger | One row per applied refund |

The worker is controlled by `Commerce:ReconciliationEnabled`. It is disabled in the integration test host.

## 2. Webhook response codes

Stripe retries any response other than 2xx with backoff.

| Response | Meaning | Operator action |
|---|---|---|
| 200 `Processed` | Applied and committed | None |
| 200 `Duplicate` | Event id already processed | None |
| 400 | Signature or payload rejected | Check the webhook signing secret configuration for the environment. Persistent 400s on real events indicate a configuration problem, not a data problem |
| 409 | Deferred refund: the payment is not yet settled (amendment 12) | None while Stripe retries. See §5 |
| 413 | Body above 256 KB | Investigate the sender. Stripe events are normally far smaller |
| 503 | `InProgress`: another delivery of the same event is still running | None. Stripe retries |
| 500 | Any other exception, including database failure. Rolled back | See §3 |

## 3. Failed webhook persistence (500, database unavailable)

**What happens:** The transaction rolls back, including the `StripeEvent` insert. No inbox row remains, so the database holds no trace of the failed delivery. Stripe keeps retrying the delivery.

**Recovery:**

1. Confirm the database is reachable again and that the application logs no further exceptions for the endpoint.
2. Wait for Stripe's automatic retries. If the retry window has passed, resend the event from the Stripe Dashboard (Developers → Events → select event → resend to the endpoint). Resending is safe: the handler is idempotent.
3. Confirm the outcome: `SELECT EventId, EventType, ProcessedAtUtc FROM StripeEvent WHERE EventId = '<event id>';` should show one row with `ProcessedAtUtc` set.

**Known gap (accepted for current scope):** A checkout event that Stripe never successfully delivers is not re-fetched by EduHub. The reconciliation worker does not poll Stripe for `Pending` orders. Recovery depends on Stripe retries or a manual resend from the Dashboard. An expired `Pending` order whose payment arrives after expiry is still honoured by settlement (ADR-0009 amendment 8), but only once the webhook arrives. ADR-0009's consequences statement that the worker covers missed events applies to refunds and reservations, not to checkout events. This is recorded for final operational acceptance.

## 4. Undelivered event recovery (Stripe side)

- Use the Stripe Dashboard event log to find deliveries that returned non-2xx or never arrived. Resend those events to the endpoint.
- Use test-mode data only in development. Do not resend live events from a development machine.
- After any resend, run the check in §3 step 3, or the refund and discrepancy queries in §5 and §7.

## 5. Deferred refunds (409, `RefundDeferred`, `RefundDeferredManualReview`)

**What happens:** A refund arrives before its payment is settled (the order is not `Paid`, `PartiallyRefunded` or `Refunded`). The delivery rolls back and returns 409. A durable `RefundDeferred` row is written once the rollback completes, keyed by refund id. The payment intent, amount and currency are in `Detail`. Re-deliveries do not create duplicates.

**Automatic handling:** Each worker pass re-fetches each open row from Stripe (batches of 50).

- Refund still `pending`: the row stays open.
- Refund `succeeded` and the order is now settled: the refund is applied in its own transaction, then the row is resolved.
- Refund `failed` or `canceled`: ignored, as for any refund that is not `succeeded`.
- Stripe lookup fails: a warning is logged and the row is retried on the next pass.

**After 24 hours** an open row moves to kind `RefundDeferredManualReview`. Nothing is discarded. It stays open, is still re-checked every pass, and is logged at warning level.

**Query open rows:**

```sql
SELECT PaymentDiscrepancyId, Kind, StripeObjectId, Detail, DetectedAtUtc
FROM PaymentDiscrepancy
WHERE Kind IN (N'RefundDeferred', N'RefundDeferredManualReview')
  AND ResolvedAtUtc IS NULL
ORDER BY DetectedAtUtc;
```

**Manual review steps:**

1. For each row, read `Detail` for the payment intent id and amount, then check the matching order status.
2. If the order has since settled, no action is needed. The next worker pass applies the refund.
3. If the payment never settled and the refund is genuine, the refund cannot be applied by the worker. Decide on the outcome with the owner. Automated refund initiation is deferred to W4-O1.
4. Closing a row is a manual `UPDATE` of `ResolvedAtUtc` under change control, with the reason recorded. There is no admin UI for this in Slice 5.

**Known gap:** A row whose payment never settles stays open indefinitely. It is never auto-closed or discarded.

**Known gap (accepted for current scope):** If writing the deferral row itself fails, the webhook returns the database error (500). The only recovery for that delivery is Stripe's retries (ADR-0009 amendment 17).

## 6. CheckoutOutcomeUnknown

**Meaning:** Stripe's checkout session request timed out or returned an error. The order stays `Pending`. The idempotency key `eduhub-checkout-{OrderId}` is never regenerated.

**Automatic handling:**

- The next checkout by the same student resumes the same order while `ExpiresAtUtc > now`. Marker age does not matter.
- Once the order is paid, the marker resolves.
- Once the order expires, `ReleaseExpiredReservationsAsync` releases its coupon reservation.

**Operator action:** Review open markers. Check whether a session exists for that order in the Stripe Dashboard (search by the `order_id` metadata). If a session was paid and the order is still open, the webhook adopts it. If adoption is not possible, the payment is flagged `RefundRequired` (§8).

```sql
SELECT PaymentDiscrepancyId, OrderId, StripeObjectId, Detail, DetectedAtUtc
FROM PaymentDiscrepancy
WHERE Kind = N'CheckoutOutcomeUnknown' AND ResolvedAtUtc IS NULL;
```

## 7. CouponOverLimit

**Meaning:** A payment was honoured after the coupon's usage limit was reached (late payment, ADR-0009 amendment 6). It is recorded once per order, with the payment intent or session id in `StripeObjectId`.

**Action:** Informational. No automatic reversal. Total honoured redemptions = `UsedCount` + count of `CouponOverLimit` rows. Do not add the rows into `UsedCount`.

```sql
SELECT PaymentDiscrepancyId, OrderId, StripeObjectId, Detail, DetectedAtUtc
FROM PaymentDiscrepancy
WHERE Kind = N'CouponOverLimit'
ORDER BY DetectedAtUtc;
```

To compare with a coupon's counted usage, read `Coupons.UsedCount` for that coupon. Do not add the `CouponOverLimit` count to it.

Review the rows and decide with the owner whether any further action is needed. Nothing is automated.

## 8. RefundRequired

**Meaning:** A second payment on an order that is already settled, an adoption conflict, or an already-enrolled grant. The payment is not refunded by EduHub.

**Automatic handling:** `ReconcileRefundRequiredAsync` closes a `RefundRequired` marker only when Stripe reports the payment intent as fully refunded (`AmountRefunded >= AmountReceived`). A partial refund leaves it open. Refunds on a second payment intent are logged as `DuplicatePaymentRefund`. They change neither the order nor its enrolments.

**Operator action:**

1. Confirm the payment and order in the Stripe Dashboard.
2. Issue the refund manually in the Stripe Dashboard (test mode in development). EduHub does not initiate refunds.
3. Wait for the next worker pass (or restart the app to trigger the startup pass). The marker closes once the payment intent is fully refunded.

```sql
SELECT PaymentDiscrepancyId, OrderId, StripeObjectId, Detail, DetectedAtUtc, ResolvedAtUtc
FROM PaymentDiscrepancy
WHERE Kind = N'RefundRequired' AND ResolvedAtUtc IS NULL;
```

## 9. Manual Stripe Dashboard refunds and reconciliation

- A refund created in the Dashboard on an order that is settled arrives as `refund.created` (and `refund.updated` when it succeeds). Only `Status = succeeded` changes money state.
- It is written to the ledger with the proportional allocation (ADR-0009 amendment 13). Expect a full refund to set the order to `Refunded` and revoke its `Active` or `Completed` enrolments (amendment 15).
- A refund on an order that is not yet settled is deferred (§5).
- A refund that would exceed the order total or uses a different currency is persisted as `RefundOverBalance` or `RefundCurrencyMismatch`. Review those rows before any further action.
- Verify the ledger after a manual refund:

```sql
SELECT r.OrderRefundId, r.StripeRefundId, r.Amount, r.CreatedAtUtc
FROM OrderRefund r
WHERE r.OrderId = <order id>
ORDER BY r.OrderRefundId;
```

Table names are the EF table names (singular for `StripeEvent`, `PaymentDiscrepancy`, `OrderRefund`, `OrderItemRefund`, `CouponReservation`). Do not run queries against a shared database without approval.

## 10. Log lines to watch

These are the only operational signals in Slice 5. There is no alert, metric or dead-letter queue (see §11).

| Level | Message fragment | Meaning |
|---|---|---|
| Warning | `no refund id and cannot be recovered automatically; manual review required` | Deferred row with no refund id. Left open |
| Warning | `is awaiting manual review (open since` | Deferred row older than 24 hours. Still re-checked |
| Warning | `moved to manual review` | Row just moved to `RefundDeferredManualReview` |
| Warning | `Could not re-fetch deferred refund` | Stripe lookup failed. Retried next pass |
| Warning | `Could not check payment intent` | `RefundRequired` check failed. Retried next pass |
| Error | `could not be recovered; it stays open` | Row-level failure. Other rows continue |
| Error | `Payment reconciliation pass failed` | Whole pass failed. Next pass runs in 5 minutes |

## 11. Remaining monitoring requirement

Slice 5 introduces **no** new infrastructure. There is no alerting, no dead-letter queue and no message broker. Operators must search the application logs for the messages in §10, and run the open-row queries in this runbook on a schedule.

Dedicated alerting is deferred to final operational acceptance. The owner has approved this deferral.

## Remaining acceptance items

| Item | Status |
|---|---|
| Migration `AddRefundReversalColumns` applied to `EduHub_Dev` | Done (2026-11-28, option a) |
| Reproducibility of the migration artifacts | Verified on scratch. Default constraint names differ between the applied script and EF/idempotent output. See `docs/database/migrations/AddRefundReversalColumns-review.md` |
| Empty-table guard on EF and idempotent paths | Not present. Any use of those paths on a populated `OrderItemRefund` needs a separately approved backfill policy |
| ADR-0009 amendment 17, failed deferral-row write | Accepted for current scope. Stripe retries are the only recovery |
| Webhook persistence failure | Accepted for current scope. Stripe retry and manual Dashboard resend |
| Missed checkout events (`checkout.session.completed`) | Accepted for current scope with the gap in §3. Not re-fetched by EduHub |
| Dedicated alerting and monitoring | Deferred to final operational acceptance |
| Automated refund initiation (W4-O1) | Deferred |
| Manual resolution of discrepancy rows | No UI. Manual SQL under change control |
