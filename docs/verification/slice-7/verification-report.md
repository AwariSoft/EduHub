# Stripe Slice 7: Test-Mode Verification Report (accepted, test-mode scope)

Status: **accepted by the owner (2026-11-29) for the test-mode scope only.** Not production/live ready. The sections below are dated session history; earlier "pending" and "open" wording is superseded by Session 5 and the acceptance section. No secrets, card data or connection strings are recorded here.

## Environment
- Stripe account: sandbox test mode (`livemode: false`). Stripe.net 53.2.0, pinned API version `2026-11-18.endive`.
- Stripe CLI: `stripe listen --forward-to https://localhost:7021/webhooks/stripe --skip-verify`, events `checkout.session.completed, checkout.session.async_payment_succeeded, checkout.session.async_payment_failed, checkout.session.expired, refund.created, refund.updated`. API version reported by the CLI at start: `2026-11-18.endive`. Signing secret matches the app's configured value (compared by hash only).
- App: `https://localhost:7021`, Development profile.
- Database: the running process writes to `EduHub_Verify_Slice7` (all order, cart and webhook rows appear there; `EduHub_Dev` has 0 orders, 0 cart items, 0 webhook events). See "Open issue: configuration source" below.

## Session 1: expired, accepted as `checkout.session.expired` verification
- Order 1, Checkout Session `cs_test_a00mZFo2lsAqmErBLwFVLGzuJL2huPUd4oIuaUQ2SU6YxsaqS3SanMMf1j`. Amount 2500 USD cents, created 07:11:41 UTC, expires 07:42:07 UTC.
- Stripe event `evt_1Uh2kN2Fb7EFJ7bwNqB1c04X` (`checkout.session.expired`): delivered, HTTP 200, `StripeEvent` row recorded (1 attempt, no error).
- Authoritative Stripe state: `status: expired`, `payment_status: unpaid`, `payment_intent: null`. No successful payment exists for this session.
- Local state: Order 1 `Status = Expired`. Cart kept (expected for an unpaid expiry). No enrolment.
- Owner decision (recorded): the first session's expiration is accepted as successful external verification of `checkout.session.expired` processing.

## Session 2: new checkout (awaiting manual payment)
- Order 2, Checkout Session `cs_test_a0UAH7Ns7zkgiDzGKRTStqieUxTVeX6jL9wU62wArm2HmkGq4q2t0gyD6G`.
- Stripe: `status: open`, `payment_status: unpaid`, `mode: payment`, `payment_method_types: [card]`, amount 2500 USD cents (25.00 USD), created 07:57:02 UTC, expires 08:27:30 UTC.
- Local: Order 2 `Status = Pending` (0), `Total` 25.0000 USD, `ExpiresAtUtc` 08:27:30 UTC, matching Stripe.

## Superseded early notes
The original "Pending steps" list and the "Open issue: configuration source" note were resolved in later sessions (webhook, refund, repurchase and Order 4 steps are recorded below). The app wrote to `EduHub_Verify_Slice7`; the override source was never identified and the process was stopped during cleanup.

## Session 2 results (verified 2026-11-29, test mode, sandbox account)
- Manual test-card payment completed. Checkout Session `cs_test_a0UAH7Ns7zkgiDzGKRTStqieUxTVeX6jL9wU62wArm2HmkGq4q2t0gyD6G`: `status: complete`, `payment_status: paid`, amount 2500 USD cents, PaymentIntent `pi_3Uh3002Fb7EFJ7bw1Amzo5dU` (`status: succeeded`, `amount_received: 2500`).
- Webhook `checkout.session.completed` `evt_1Uh3022Fb7EFJ7bwk0ftX9MU`: HTTP 200, processed, 1 attempt, no error. Order 2 `Paid` (1), `PaidAtUtc` set, `StripePaymentIntentId` stored.
- Financial snapshot (OrderItem 2): PricePaid 25.0000, CommissionPercent 20.00, PlatformFee 5.0000, InstructorEarning 20.0000. Matches expected.
- Cart cleared (0 rows). Enrolment 1: `Status = Active` (0), order 2, not revoked.
- Duplicate delivery: `stripe events resend evt_1Uh3022Fb7EFJ7bwk0ftX9MU` returned HTTP 200. `Attempts` stayed 1, one enrolment, order unchanged.
- Partial refund `re_3Uh3002Fb7EFJ7bw190uNdQa` (10.00 USD): `refund.created` `evt_3Uh3002Fb7EFJ7bw1woILnpL` and `refund.updated` `evt_3Uh3002Fb7EFJ7bw1Cti0UFf` both HTTP 200. Order `PartiallyRefunded` (4), RefundedTotal 10.00, enrolment still Active.
- Full refund `re_3Uh3002Fb7EFJ7bw1KTfURaR` (remaining 15.00 USD): `evt_3Uh3002Fb7EFJ7bw1C3aXm4y` and `evt_3Uh3002Fb7EFJ7bw1skK20cU` both HTTP 200. Order `Refunded` (3), RefundedTotal 25.00. Enrolment 1 `Revoked` (3), reason "Order fully refunded", row retained.
- Refund ledger: OrderRefund 1 (10.00) and 2 (15.00). OrderItemRefund reversals: instructor 8.00 + 12.00 = 20.00; platform fee 2.00 + 3.00 = 5.00. Reconciles to the original snapshot.
- Learning history: NOT verifiable. Course 1 has 0 lessons and LessonProgress has 0 rows, so no progress exists to preserve. The enrolment row itself is retained (Revoked, not deleted). Needs a course with lessons to test properly.
- Stripe-side note: the PaymentIntent has no `application_fee_amount` or transfer. Platform fee and instructor earning are internal ledger amounts only (no Stripe Connect split), which matches the internal-amount expectation.

## Repurchase checkpoint (awaiting manual payment)
- Course 1 re-added to cart through the Student Q&A "Add to cart" action (revoked enrolment, no duplicate row created before payment).
- Order 3, Checkout Session `cs_test_a0l1zY2ljoXhkfhEvf7ruCPpycF4yz4V6TudMZXNtjWSNUq30tjByIx1bk`: Stripe `status: open`, `payment_status: unpaid`, `mode: payment`, amount 2500 USD cents, `payment_intent: null`, expires 08:36:59 UTC (matches `Order.ExpiresAtUtc`). Local order `Pending` (0), `Total` 25.0000 USD, one OrderItem (course 1, PricePaid 25.0000).
- Enrolment 1 still `Revoked` (3) and still linked to Order 2 until payment completes.

## Session 3: Order 3 repurchase, learning history and full refund (verified 2026-11-29)
- Part A (Order 3, test mode): Checkout Session `cs_test_a0l1zY2ljoXhkfhEvf7ruCPpycF4yz4V6TudMZXNtjWSNUq30tjByIx1bk` `complete`/`paid`, `mode: payment`, amount 2500 USD cents, `livemode: false`, metadata `order_id=3`. PaymentIntent `pi_3Uh3A92Fb7EFJ7bw0tx6ye7s` `succeeded`, `amount_received: 2500`. Webhook `checkout.session.completed` `evt_1Uh3AA2Fb7EFJ7bwO1ayl3RJ`, API version `2026-11-18.endive`, HTTP 200 and processed (1 attempt, no error).
- Local Order 3: `Paid`, `PricePaid` 25.0000, `CommissionPercent` 20.00, `InstructorEarning` 20.0000, `PlatformFee` 5.0000. Enrolment 1 reactivated from Revoked to Active and relinked to Order 3. No duplicate enrolment. Cart empty. Order 2 unchanged (`Refunded`, RefundedTotal 25.00, two OrderRefund rows, reversals 20.00 and 5.00).
- Part B baseline (saved to `docs/verification/slice-7/part-b-baseline.txt`): LessonProgress 2 rows (lessons 1 and 2 of fictional section, enrolment 1). These fictional rows were inserted directly into `EduHub_Verify_Slice7` only, because no application service records lesson progress. Curriculum rows were inserted directly too; `CurriculumService` would not accept them because the course is not a Draft. Limitation: this is not an end-to-end path through application services.
- Delayed refund replay for Order 2 (`stripe events resend` of its four refund events, while Enrolment 1 was Active under Order 3): all four HTTP 200 and already processed. Enrolment 1 stayed Active under Order 3, Order 3 stayed Paid, no PaymentDiscrepancy rows.
- Full refund of Order 3: Stripe refund `re_3Uh3A92Fb7EFJ7bw0NdLwVpc` `succeeded`, 2500 cents. Events `evt_3Uh3A92Fb7EFJ7bw0S2Bf9CK` (`refund.created`) and `evt_3Uh3A92Fb7EFJ7bw0zEzVAwf` (`refund.updated`) processed, no error. Local: Order 3 `Refunded` (RefundedTotal 25.00). Enrolment 1 `Revoked` (`RevokedAtUtc` set, reason "Order fully refunded"), row retained. OrderRefund 3 (25.00). OrderItemRefund 3 reverses instructor 20.00 and platform fee 5.00, reconciling to the original snapshot.
- Learning history after refund: LessonProgress still 2 rows, unchanged. Baseline file is the comparison.
- Automated check: `Refund_of_an_older_order_after_repurchase_does_not_revoke_the_new_access` (PaymentSlice5Tests) passes (1/1).

## Newer-purchase protection
Superseded by Session 5 (Order 4 repurchase and refund-event replay).

## Session 4 (2026-11-29): final repurchase check: BLOCKED, not verified
- Status: **blocked.** The owner reported a completed final repurchase. Neither Stripe nor `EduHub_Verify_Slice7` shows it. Checked at about 08:15 and 08:16 UTC: Stripe lists only three Checkout Sessions (Orders 1, 2 and 3). The database has 3 orders, 0 cart items, and no Order 4. The newest `StripeEvent` is from 08:12:47 UTC (the Order 3 refund). Nothing was marked verified.
- Not verified because it depends on the missing Order 4: Order 4 Paid and its financial snapshot, Enrolment 1 reactivation to Order 4, cart cleared after the repurchase, LessonProgress after reactivation (still 2 rows, but the reactivation has not occurred), and the newer-purchase protection replay.
- Verified without Order 4:
  - Replay of Order 2 and Order 3 refund events (six `stripe events resend`, all CLI exit 0). Before and after snapshots are identical: Orders 1/2/3 (Expired/Refunded/Refunded), Enrolment 1 Revoked under Order 3, 3 OrderRefund rows, 3 OrderItemRefund rows, 2 LessonProgress rows, 0 PaymentDiscrepancy rows. Each replayed event shows Attempts 1. This is duplicate-event replay protection only. It does not prove that a previously unprocessed delayed refund is handled, and it does not prove the newer-purchase protection.
- Build (`dotnet build EduHub.slnx -warnaserror`): exit 0, 0 warnings, 0 errors.
- Transitive vulnerability audit (`dotnet list EduHub.slnx package --vulnerable --include-transitive`): exit 0, no vulnerable packages.
- Tests: Architecture 2/2 exit 0; Unit 102/102 exit 0; Integration 203/203 exit 0. Total 307, the baseline is preserved. Logs in `docs/verification/slice-7/final-verification-logs/`.
- Learning history (Part B) remains a direct-database preservation check. Fictional lessons and progress were inserted directly into `EduHub_Verify_Slice7`. This verifies database preservation and enrolment lifecycle only, not an end-to-end learning-progress recording workflow.
- Remaining to do once Order 4 exists: confirm the Checkout Session and PaymentIntent (25.00 USD, test mode), the webhook processed, Order 4 Paid with the 20%/5.00/20.00 snapshot, Enrolment 1 Active under Order 4 with no duplicate, cart cleared, LessonProgress unchanged, and Orders 1-3 and refund ledgers unchanged. Then replay Order 2 and 3 refund events and confirm the Order 4 enrolment stays Active.

## Session 5 (2026-11-29): Order 4 final repurchase, webhook, replay and acceptance

Scope: test mode, `EduHub_Verify_Slice7` only. No purchases or refunds were made beyond Order 4. No migrations applied. `EduHub_Dev` not modified. Not committed or pushed.

### Password reset (authorised, fictional account only)
- The owner reset the password for user 3 [redacted-identifier] Student) through a temporary Identity utility [redacted-identifier] / [redacted-identifier] The utility was not committed, and the password was never printed or stored. The utility was removed during cleanup.

### Order 4 (final repurchase)
- Student Q&A "Add to cart" (course 1). Cart line 25.00 USD, no discount. "Continue to secure payment" created Order 4 (`Pending`) and Checkout Session `cs_test_a0v2avpqKVY0XuYxQvltJQoEJpnP9VojkG8lk9KtlUbUenHEajXwPASbCY`, expiry 2026-11-29 13:10:20 UTC. The Stripe-hosted page showed "EduHub sandbox", $25.00 and the test-mode prompt.
- Owner completed the test-card payment manually.
- PaymentIntent recorded on the order: `pi_3Uh7Px2Fb7EFJ7bw04zBQyb`. `PaidAtUtc` 2026-11-29 12:40:51.02.

### Webhook
- `checkout.session.completed` `evt_1Uh7Py2Fb7EFJ7bwdEkcCCDY`: received 12:40:51.018, processed 12:40:51.067, 1 attempt, no error.

### Database state after payment (read-only queries)
- Order 4: `Paid` (1), Total 25.0000, CommissionPercent 20.00, RefundedTotal 0, StripeSessionId and PaymentIntentId stored, PaidAtUtc set.
- OrderItem 4: PricePaid 25.0000, CommissionPercent 20.00, PlatformFee 5.0000, InstructorEarning 20.0000.
- Enrollment: 1 row only (no duplicate). Enrollment 1: `Active` (0), OrderId 4, PricePaid 25.0000, not revoked.
- Cart: 0 items.
- LessonProgress: 2 rows (ids 1 and 2, lessons 1 and 2, enrollment 1). CompletedAtUtc 2026-11-29 08:20:00 and 08:25:00. Identical to `part-b-baseline.txt`.
- Orders 2 and 3: `Refunded` (3), RefundedTotal 25.00 each, RefundedAtUtc unchanged.
- Refund ledger: OrderRefund 3 rows (10.00, 15.00, 25.00), OrderItemRefund 3 rows (instructor reversals 8.00, 12.00, 20.00; platform fee reversals 2.00, 3.00, 5.00). Unchanged from the Session 3 values.
- PaymentDiscrepancy: 0 rows.

### Duplicate-event replay (Orders 2 and 3)
- Replayed through the existing Stripe CLI listener with `stripe events resend`, six events: `evt_3Uh3002Fb7EFJ7bw1woILnpL`, `evt_3Uh3002Fb7EFJ7bw1Cti0UFf`, `evt_3Uh3002Fb7EFJ7bw1C3aXm4y`, `evt_3Uh3002Fb7EFJ7bw1skK20cU`, `evt_3Uh3A92Fb7EFJ7bw0S2Bf9CK`, `evt_3Uh3A92Fb7EFJ7bw0zEzVAwf`. All returned CLI exit 0.
- Each event already had `ProcessedAtUtc` set and `Attempts` 1 before and after the replay. The database showed no state change: Order 4 Paid, Enrollment 1 Active under Order 4, OrderRefund 3 rows, OrderItemRefund 3 rows.
- This is **duplicate-event replay protection only**. It is not first-time delayed refund processing. The first-time case is covered by the automated test below, not by this replay.

### Automated tests (reused, no source or test changes since the last run)
- Build with warnings as errors: exit 0, 0 warnings, 0 errors (earlier session).
- Vulnerability audit (transitive): no vulnerable packages.
- Architecture 2/2, Unit 102/102, Integration 203/203. Total 307 passing (earlier session logs in `final-verification-logs/`).
- `Refund_of_an_older_order_after_repurchase_does_not_revoke_the_new_access` (PaymentSlice5Tests): passes. It is the automated check for delayed refunds of an older order not revoking a newer purchase.

### Evidence limits
- Stripe API evidence for Order 4 was **not retrieved**. The read-only Checkout Session status, `payment_status`, `amount_total`, `livemode` and expiry checks could not be run because the permission classifier blocked reading the local test key from the CLI config. No other route was used. The Order 4 facts above come from the local database and the processed webhook. The test-mode basis is the `cs_test_` session ids, `livemode:false` on the events and sessions read, the sandbox account, and the gateway's rejection of live-mode events. The `pi_` prefix is not used as proof.
- Account-level `livemode` was not verified directly from the Stripe account endpoint.
- Learning history (Part B) verifies database preservation and enrolment lifecycle only. Fictional lessons and progress were inserted directly. No application service recorded progress, so this is not an end-to-end progress workflow.

### Sanitised evidence kept
- `docs/verification/slice-7/sanitized-raw-evidence/refund-full.json`, `refund-partial.json`, `refund-full.err`, `refund-partial.err`. Scanned: no webhook, client or API secret patterns.

### Cleanup
- Verification-only Stripe listener process stopped. The running application was not restarted.
- Temporary password-reset utility `D:\DEPI\tmp-verify-tools\password-reset` deleted.
- `.playwright-mcp/` (browser snapshots and console logs) deleted.
- Raw `.tmp-keep/slice7/` contents deleted, including webhook signing secret and client secret material. The refund outputs were kept sanitised as above.
- `.tmp-keep/slice7/` was locked by a process outside this shell at the time of the first removal attempt. It is empty. It was **removed** later in the session; the directory is confirmed absent at the closure checkpoint (2026-11-29). This line supersedes the earlier "locked" wording.
- `.tmp-keep/backup`, `.tmp-keep/bad`, the earlier `.tmp-keep` files and `eduhub-dev-baseline-2026-11-29.txt` predate this slice. They were kept.
- `EduHub_Dev` re-checked read-only: 9 migrations, last `20261128103819_AddRefundReversalColumns`, Order/OrderItem/Enrollment/StripeEvent/Coupon/CouponReservation/PaymentDiscrepancy/OrderRefund all 0. Matches the baseline exactly.

### Acceptance status
- Repurchase, payment, webhook, financial snapshot, enrolment reactivation, duplicate prevention, cart clearing and older-refund replay: verified as above.
- Stripe API read-back for Order 4 and account-level livemode: not verified (see evidence limits).
- **Owner accepted the Slice 7 external walkthrough on 2026-11-29 within this test-mode scope.** The Stripe milestone is accepted for test mode only. Live-mode payment deployment is outside the accepted scope; no production/live readiness is claimed.

### Milestone closure checkpoint (2026-11-29, documentation-only)
- Prompt 18 final acceptance completed within the test-mode scope. Slices 1–7 completed.
- Migrations: all nine applied to `EduHub_Dev` (latest `20261128103819_AddRefundReversalColumns`). `EduHub_Dev` was re-checked read-only in Session 5 against `eduhub-dev-baseline-2026-11-29.txt`.
- Automated tests: 307 passed (Architecture 2, Unit 102, Integration 203), 0 warnings with `-warnaserror`, no vulnerable packages. These results come from the earlier run. The tests were **not rerun** for this documentation-only checkpoint, and no source, test or migration file changed.
- Owner accepted the external Stripe test-mode verification on 2026-11-29, within the scope stated at the top of this report.
- Stripe is disabled by default (`Stripe:Enabled=false`). The test secret key remains in User Secrets only.
- Cleanup verified at the checkpoint: `EduHub_Verify_Slice7` absent from `sys.databases`; no `EduHub.Web` or `stripe` process running; `.tmp-keep/slice7/`, the password-reset utility and `.playwright-mcp/` absent.
- EF warning 10622 (accepted, M3) applies to two required relationships to the soft-filtered Course entity: `CartItem.Course` (`CommerceConfigurations.cs:42`) and `OrderItem.Course` (`CommerceConfigurations.cs:191`), both `DeleteBehavior.NoAction`.
- Concurrent refund test `Concurrent_refunds_on_one_order_cannot_exceed_its_total` (`PaymentSlice5Tests.cs:356`) asserts one Applied, one FlaggedForReview, a refunded total of 6.00 and one ledger row. It does not assert `RefundOverBalance`. That assertion is in a different test.
- Enrolment: unique index `UX_Enrollment_StudentId_CourseId`; Student, Course and Order foreign keys use `NoAction`.
- **Test-mode scope only. Not production or live-mode ready.** Live-mode payment deployment is outside the accepted scope.

## Residual limitations (owner-accepted)
- M3: EF warning 10622 on `OrderItem`->`Course`; mitigated by `QueryFilterProbeTests` and the `OrderItem` snapshot columns.
- L1: no automated two-connection test of success versus async failure.
- L2: `wasExpired` label uses a stale snapshot; cosmetic.
- Learning history verified at database level only. Event replay proves duplicate protection only; first-time delayed refund processing is covered by automated tests only.
- Deferred: Stripe Connect, automated payouts, refund initiation UI, alerting, dead-letter infrastructure, missed-event re-fetch.
