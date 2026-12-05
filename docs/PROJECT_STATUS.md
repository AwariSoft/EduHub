# EduHub Project Status

**Last updated:** 2026-11-29
**Phase:** Foundation (Week 1)
**Current task:** W1-01 ✅ Complete · W1-09/W1-10 (auth) 🔄 in progress: code written and automated tests passing; browser, responsive and Mailpit checks pending · W1-04 (frontend foundation) 🔄 in progress: layouts, partials, sidebar ViewComponent and JS written; Playwright responsive check and Figma comparison pending · Instructor course curriculum builder 🔄 code complete and integration-tested (17 tests); browser/responsive check and migration `AddLessonDescription` approval pending · Video storage and upload (Milestone B) 🔄 partial: storage abstraction, entity, migration (not applied), curriculum delete paths and pure upload/playback rules done; upload/playback services, processor, worker, controllers, JS and Azurite tests pending (see section below)
**Test status (`dotnet test EduHub.slnx`, latest run):** 21 unit passed (3 OwnershipGuard + 17 video rules + 1 event publisher isolation); 57 integration passed (0 failed, 0 skipped), including 12 new engagement tests in `tests/EduHub.Tests.Integration/Engagement/`. Build: 0 errors, 0 warnings. `EduHub.Tests.Architecture` contains no tests yet (it reports "No test is available").
**Plan:** [plans/MASTER_PLAN.md](plans/MASTER_PLAN.md) · [plans/DECISIONS_REGISTER.md](plans/DECISIONS_REGISTER.md) · phase files in `docs/plans/`

## Completed
| Item | Location |
|---|---|
| Requirements (123 FRs, BRs, assumptions/questions, traceability, acceptance criteria) | `docs/requirements/` |
| Design documentation (59 screens analysed, components, responsive, frontend plan) | `docs/design/` |
| Architecture docs and ADR-0001..0014 (all still **Proposed**) | `docs/architecture/`, `docs/decisions/` |
| Database design and migration strategy | `docs/database/` |
| Execution plan: master backlog (63 tasks), 5 phase plans, decisions register | `docs/plans/` |
| **W1-01: Solution skeleton** | Solution file, 3 app projects, 3 test projects, DI composition, health endpoint |

## In progress
- Authentication/authorization (W1-09/W1-10): Data, Services and Web layers written; build passes with 0 warnings.
  - Automated tests (`dotnet test EduHub.slnx`): 3 unit (OwnershipGuard) and 19 integration (`tests/EduHub.Tests.Integration/Auth/`) pass. Integration tests run against a throwaway LocalDB database `EduHub_Test_<guid>` that is created by migrations and dropped afterwards. They cover anonymous redirects, register (overposting ignored), valid/invalid/unknown-email login, unconfirmed and deactivated accounts, lockout, logout with antiforgery, Student/Instructor/Admin area restrictions, apply-to-teach (stays Student, Pending), open-redirect guard, and forgot-password non-enumeration.
  - Cross-user (IDOR) is covered at the guard level only (`OwnershipGuard` unit tests); profile routes take no ID, so there is no HTTP route to exercise it end to end yet.
  - Migration `20261127174223_InitIdentityAndProfiles` is **applied to `EduHub_Dev`** (verified 2026-11-28 with a read-only `__EFMigrationsHistory` query). The earlier "not applied" wording was out of date. Its formal review sign-off (001-* review files) is still pending.
  - Pending: Mailpit walkthrough, Playwright/responsive check against the Bootstrap design, migration review sign-off.
  - Limitation: instructor approval UI deferred to W2-13/W4-04 (approval is available only through the service layer for now).

## Stripe Checkout integration (test mode; approved plan `docs/plans/stripe-integration-approved-plan.md`)
Status: **accepted for the test-mode scope** (owner decision 2026-11-29; Prompt 18 final acceptance completed within this scope; Slices 1–7 completed). Not production/live ready. Slice 1 (docs and inspection) done. Slice 2 (schema) written, verified against LocalDB scratch databases, and **applied to `EduHub_Dev` on 2026-11-28** under the user's conditional approval (six pending migrations, see below). Slice 3 (checkout snapshots, zero-total checkout, EF 10622 decision) complete. Slice 4 (gateway, hosted Checkout, webhook inbox, settlement, reconciliation) code and tests complete; verified 2026-11-28, and hardened by the bounded Slice 4 hardening pass (dependency pins, coupon over-limit accounting, checkout reliability, deterministic race test; see below). Slice 5 (refund reconciliation, refund ledger, enrolment revocation and reactivation, reconciliation worker) code and tests complete; verified 2026-11-28 (see Slice 5 notes). Slice 6 (student cart, checkout, payment status, orders and receipts): code, tests, browser and responsive verification complete; **conditionally accepted for development** on 2026-11-28, with seven target-size control groups below the 44 px standard deferred to the consolidated accessibility audit (see Slice 6 notes). Checkout provider failure is verified by automated integration testing only. Real Stripe hosted Checkout verification in test mode is complete (sandbox account, `cs_test_` sessions). Slice 7 (test-mode Stripe CLI walkthrough) has **no new walkthrough code**; its credential-independent prerequisites were verified on 2026-11-29, a bounded correction added `checkout.session.async_payment_failed` handling on 2026-11-29, and the external walkthrough was completed and accepted by the owner on 2026-11-29 (see Slice 7 notes). The overall Stripe milestone is **accepted for the test-mode scope**. Stripe is disabled by default (`Stripe:Enabled=false`). Migration `AddRefundReversalColumns` is **applied** to `EduHub_Dev` (2026-11-28); `EduHub_Dev` has nine applied migrations. Verified automated baseline: 307 passing tests (2 architecture, 102 unit, 203 integration), including the 9 `async_payment_failed` regression cases added on 2026-11-29.

Slice 1 (done, docs only):
- Decisions recorded: Q-04 commission 20% (`Commerce:CommissionPercent`, snapshotted per item); Q-05/BR-21 full refund revokes that order's enrolments only, partial never revokes; Q-09 and ADR-0009 Accepted with six amendments; Q-22 `Commerce:Currency` default USD; W4-O1 = optional admin refunds, W4-01 = certificates. Blocker "Q-04 commission value" removed.
- Enrolment access call sites (inspected, for revocation and playback):
  - `EnrollmentService.IsEnrolledAsync`: Active or Completed only. Revoked gets no access automatically.
  - `EnrollmentService.FindEnrollmentIdAsync` / `GrantAsync`: returns **any** existing row, including a revoked one. Re-purchase must reactivate the row (slice 5).
  - `CartPricer` (enrolled-course filter) and `CartService` (already-enrolled check): Active or Completed only.
  - `NotificationObserver`: notifies Active only.
  - `AnnouncementService`, `QaService`: call `IsEnrolledAsync`.
  - Playback: `PlaybackService` is not built yet (W2-10); it must use the same Active or Completed rule.
- Enum decisions: `EnrollmentStatus.Revoked = 3` (new; `Cancelled = 2` stays unused and distinct). `OrderStatus.PartiallyRefunded = 4` (no renumbering).
- Current gap: the `CK_Enrollment_Status` check is `IN (0,1,2)`. Slice 2 must widen it to include 3.

Slice 2 (schema written; chain applied to `EduHub_Dev` 2026-11-28):
- Entities: `Commerce.cs` (Order/OrderItem/Coupon money and Stripe fields, commission snapshots, `RowVersion`), `Enrollment.cs` (`Revoked = 3`, `OrderId`, revocation fields), `PaymentRecords.cs` (StripeEvent, OrderRefund, OrderItemRefund, CouponReservation, PaymentDiscrepancy).
- Configurations: `CommerceConfigurations.cs`, `EngagementConfigurations.cs`, `PaymentConfigurations.cs`; all FKs NoAction; CHECK constraints and filtered unique indexes per plan.
- Migration `20261128072617_AddStripePaymentSchema` hand-edited for populated databases: nullable add, backfill with THROW guard, duplicate Pending expiry, then NOT NULL, CHECKs, indexes, FKs. `SET XACT_ABORT ON` added so the THROW rolls back.
- Review note: `docs/database/migrations/stripe-payment-schema-review.md` (static review, findings, remaining checklist).
- SQL script regenerated: `docs/database/migrations/AddStripePaymentSchema.sql`.
- Verification (2026-11-28, actual exit codes): `dotnet build EduHub.slnx -warnaserror` exit 0, 0 warnings. Unit exit 0 (39 passed). Integration exit 1: 92 passed, 1 failed. The failure is the intentional EF 10622 known-issue test, not a skip. Architecture exit 0 (2 passed).
  - Schema tests (`tests/EduHub.Tests.Integration/Commerce/`): 30 constraint, FK, unique-index and RowVersion tests; 4 legacy-data migration tests run on a populated scratch database (`AddCommerce` → seeded → head); 1 soft-delete readability test passes.
  - Architecture: previously reported "no tests" because the project contained no `.cs` files. Resolved by `LayerDependencyTests.cs` (2 real NetArchTest rules).
- Apply to `EduHub_Dev` (2026-11-28, via `dotnet ef database update`, not sqlcmd): pre-apply backup `<local backup folder>/dev-apply-20261128-095413/EduHub_Dev.bak` (CHECKSUM, RESTORE VERIFYONLY passed). Exit 0. `__EFMigrationsHistory` now has all 8 rows. Pre-apply `EduHub_Dev` held zero user rows, so legacy USD and zero-commission backfill touched no data. Post-apply: 34 tables, 35 CHECK, 43 FK, `UX_Order_Student_Pending` present, no pending model changes, record counts unchanged (all 0).
- Fixed: GO/batch-separation defect (Msg 207 `Invalid column name 'InstructorProfileId'`). Root cause: EF's idempotent script put the `ALTER TABLE ... ADD InstructorProfileId` and the backfill that references it in one batch, and the generated Stripe section had no `GO` separators. Fix: `docs/database/migrations/tools/New-IdempotentScript.ps1` inserts `GO` before each column-0 `IF NOT EXISTS (` guard and sets `SET ANSI_NULLS ON`, `SET QUOTED_IDENTIFIER ON`, `SET XACT_ABORT ON` in the header. Regenerated `dev-apply-2026-11-28/pending-chain.sql` (CatalogProfiles → AddStripePaymentSchema: 99 guards, 107 GO) and `AddStripePaymentSchema.sql`.
  - Change of kind: `AddStripePaymentSchema.sql` was a non-idempotent `AddCommerce → AddStripePaymentSchema` range script. It is now an idempotent range script (53 guards, 56 GO), so it can run against any database at or after `AddCommerce`.
  - Migration `.cs` source was NOT changed. The backfill SQL and schema semantics are unchanged.
  - Second defect found during the fix: sqlcmd defaults `QUOTED_IDENTIFIER` to OFF without `-I`, and the filtered index creation failed with Msg 1934. The generator now sets it in the header.
  - Test matrix (sqlcmd `-b -f 65001`, fresh `EduHub_Scratch_<guid>` DBs, dropped afterwards):
    - Repro, original `AddStripePaymentSchema.sql` at `AddCommerce`: exit 1, Msg 207 at line 102, history stayed at 7.
    - Test A, empty DB at `CatalogProfiles`, corrected `pending-chain.sql`: run 1 exit 0, run 2 exit 0. History 8 rows. 34 tables, 35 CHECK, 43 FK, 96 index rows. Catalog identical to the `dotnet ef` reference (exit 0).
    - Test B, populated DB at `AddCommerce` (4 legacy orders, 1 coupon, 1 enrollment), corrected Stripe artifact: run 1 exit 0, run 2 exit 0. Counts 4/4/1/1 and sums 56/56/10/3 unchanged. Pending 3→2 and Expired 0→1 (the intended duplicate expiry). Validation: bad_commission_or_fee 0, bad_earning_split 0, bad_currency 0, bad_order_commission 0, instructor_mismatch 0, history_rows 8, history_stripe 1. Catalog diff vs reference exit 0.
  - Not run in this fix: a deliberately failing batch to exercise the XACT_ABORT rollback path; a populated run of the full `pending-chain.sql` from `CatalogProfiles`; `dotnet build`/`dotnet test` re-run for this change (no code changed).
  - `EduHub_Dev` was not modified at the time of this fix (history then had 8 rows; it has 9 after `AddRefundReversalColumns`, see Slice 5).
- Slice 3 (initially recorded as in progress; completed in the entry below):
  - EF 10622 decision (Option C): required CourseId FKs kept (NoAction, non-nullable). Course soft-delete filter named `Course.SoftDelete`. Named bypass used only in `OrderService.GetOwnedReceiptAsync` (owner-scoped, null otherwise) and `CartPricer.QuoteAsync`. No migration. Residual model-level 10622 documented. See `docs/database/migrations/stripe-payment-schema-review.md`.
  - Complete (code, tests, docs). Implemented in `OrderService.PlaceOrderAsync`: purchase-time snapshots on Order and OrderItem (InstructorProfileId, CommissionPercent, PlatformFee, InstructorEarning, ListPrice, DiscountApplied, PricePaid, CourseTitle); commission and currency from `Commerce:CommissionPercent` (default 20) and `Commerce:Currency` (default USD), validated at startup; one shared `FinancialSnapshot.Split` (per-line minor-unit rounding, fee + earning = price); zero-total checkout is Paid with zero split and enrols immediately in the same transaction; Enrollment.OrderId now links the granting order (`IEnrollmentService.GrantPaidAsync(orderId, ...)`); pending checkouts hold coupons atomically (`ExecuteUpdate`) and do not touch the cart; unavailable and soft-deleted courses are refused at checkout.
  - Pending-order decision: a stale Pending order is set to Expired and its coupon hold released before a replacement Pending order is created (plan line 21). This keeps `UX_Order_Student_Pending` satisfied without creating a second Pending order.
  - Verification (actual exit codes, 2026-11-28): `dotnet build EduHub.slnx -warnaserror` exit 0. Unit exit 0 (49 passed). Integration exit 0 (114 passed, 0 failed, 0 skipped). Architecture exit 0 (2 passed).
  - Tests added: `Unit/Commerce/FinancialSnapshotTests` and rounding in `PricingTests`; `Integration/Commerce/CheckoutSnapshotTests` (zero-total, pending snapshot with no Stripe call, discounted hold, multi-instructor, per-line rounding, commission change not rewriting history, rollback on failed enrolment, duplicate pending replacement, minimum charge, coupon used up, coupon reserved by another checkout, unavailable or soft-deleted course); `SoftDeleteHistoryTests` raw KnownIssue replaced by the passing characterisation `Raw_Order_Item_Course_Include_Excludes_Item_After_Course_Soft_Delete`.
  - Model validation review (`QueryFilterProbeTests`): EF 10622 is emitted for exactly two required relationships to the filtered Course entity: `CartItem.Course` and `OrderItem.Course`. Both are handled by the named bypass (cart pricing and owner-scoped receipts). No 10622 was emitted for the other required relationships probed (CourseTag, Section, Lesson, VideoAsset, Enrollment, Q&A, announcements, LessonProgress). The probe only inspects EF model validation, so this is not a complete audit of query behaviour.
  - Known limitations (carried into Slice 4):
    - (Resolved in Slice 4) Expired-then-paid is handled by settlement. Concurrent duplicate Pending inserts map to `ConflictException`. Pending holds are released by reconciliation.
    - EF 10622 remains a residual model-validation warning for CartItem and OrderItem (accepted under Option C; not suppressed).
    - Only USD is supported until more currencies have approved minimum charges.
    - `ExecuteUpdate` on coupon usage does not bump `Coupon.RowVersion`. Admin edits that set only their own fields are unaffected; revisit if admin edits ever depend on the row version.
    - Free enrolment (`EnrollFreeAsync`) does not create an order, so it has no OrderItem snapshot. Its price is always 0.
    - Enrolment rows are not reactivated on re-purchase (`FindEnrollmentIdAsync` returns any row). Resolved in Slice 5.

- Slice 4 (complete: code, tests, docs; test mode only; no live Stripe calls, no `EduHub_Dev` change, no migration):
  - Gateway: `IPaymentGateway` (Stripe-free contract) with `StripePaymentGateway` as the only class that references the Stripe SDK. Hosted Checkout in `payment` mode, `card` only, expiry set from the order window, idempotency key `eduhub-checkout-{OrderId}`, up to 3 attempts on transient errors (network, 429, 5xx). Webhook verification uses the raw body, a 300 s tolerance, and rejects live-mode events and API-version mismatches (unless the dev-only `AllowApiVersionMismatch` is set).
  - Configuration: `StripeOptions` (`Stripe` section; defaults `Enabled=false`). `StripeOptionsValidator` runs on start: enabled requires `sk_test_`/`rk_test_`, `whsec_`, and an absolute https `PublicBaseUrl`. Keys are never committed; `appsettings.json` holds empty placeholders.
  - Checkout: `PaymentCheckoutService.StartCheckoutAsync` creates the order through `OrderService`, expires replaced Pending orders best effort, returns Paid without a provider call for zero totals, and persists `StripeSessionId` conditionally on Pending. If Stripe is disabled or the create fails with a definite rejection, its own order is expired and `UnavailableMessage` is returned.
  - Checkout reliability (hardening pass, ADR-0009 amendments 7–9):
    - Idempotency key `eduhub-checkout-{OrderId}` is reused on every attempt and on resume. It is never regenerated after a timeout.
    - Outcome unknown (no response, 409, 5xx): the order stays Pending and is not expired. A `CheckoutOutcomeUnknown` discrepancy is opened. The next checkout for that student resumes the same order with identical parameters, so no second order is created.
    - Session created but not saved (`DbException` on the conditional update): the session id is recorded on the marker and the session is left to expire. A payment on it is adopted by the `order_id` metadata in the webhook when the order is still open and unbound, otherwise flagged `RefundRequired`.
    - Settlement resolves open `CheckoutOutcomeUnknown` markers when the order is paid.
    - `StripePaymentGateway.ExpireSessionAsync` now actually suppresses Stripe's already-complete/expired rejection. The earlier `catch` was dead code because retry wrapping converted the exception first.
  - Coupon accounting (hardening pass, ADR-0009 amendment 7): `UsedCount` is in-limit consumption only and never exceeds `UsageLimit`. `CK_Coupon_Usage_Within_Limit` is unchanged. Each late over-limit redemption is recorded once per order as `CouponOverLimit`, with the payment intent (or session) id and both ids in the detail. Honoured over-limit redemptions are reported separately from `UsedCount`. Changes are in code only; no migration.
  - Concurrency: `SqlErrors` maps SQL 2601/2627 (and `DbUpdateConcurrencyException`) to `ConflictException` in `OrderService`. This closes the Slice 3 limitation on concurrent duplicate Pending inserts. `EnrollmentService.GrantAsync` treats a unique violation as "already enrolled" and re-reads. The race test is now deterministic: a `SaveChangesInterceptor` gate pauses one checkout before its Order insert, a competing Pending order commits, and the gate is released. The test asserts `ConflictException`, one Pending order, no Stripe session, and unchanged coupon counts.
  - Dependencies (hardening pass): `System.Security.Cryptography.Pkcs` and `System.Security.Cryptography.Xml` pinned to 10.0.15 in `EduHub.Data` (advisories GHSA-846f-f764-76mx, GHSA-2fmv-rv2c-59x7, GHSA-37gx-xxp4-5rgx, GHSA-w3x6-4m5h-cxqf, GHSA-c399-9853-6jmj). No major upgrade. The `NU1902`/`NU1903` suppression was removed.
  - Webhooks: `StripeWebhookController` (`POST webhooks/stripe`, anonymous, antiforgery ignored, 256 KB cap, raw-byte read, `Stripe-Signature` header). `PaymentWebhookService` verifies the signature before any DB access, then inserts a `StripeEvent` inbox row (unique `EventId`). A duplicate that is already processed returns Duplicate (200). An unprocessed duplicate returns InProgress (503, corrected from 409 by amendment 19) so Stripe retries. Any failure rolls the whole delivery back.
  - Settlement (`PaymentSettlementService`): conditional `ExecuteUpdate` Pending/Expired → Paid, so a second delivery cannot double-fulfil. Mismatched amount or currency, unknown session, and second payment on an already-paid order are recorded as `PaymentDiscrepancy` rows and are not fulfilled. Held coupon → Consumed (`UsedCount+1`, `ReservedCount-1`). Expired-then-paid is honoured: the coupon is re-consumed if there is room, otherwise the order is still fulfilled and flagged `CouponOverLimit`.
  - Coupon limit change: the schema check `CK_Coupon_Usage_Within_Limit` made the first version of the over-limit path fail with a SQL error. The hardening pass keeps the constraint and flags over-limit honoured redemptions as `CouponOverLimit` rows, so they are reported separately from `UsedCount`. Refunds are not automated until Slice 5.
  - Reconciliation: `ReleaseExpiredReservationsAsync(nowUtc)` expires overdue Pending orders and releases their holds in one transaction. It calls `IPaymentGateway.ExpireSessionAsync` only after commit, and a gateway failure is logged as a warning, not an error. It is an on-demand method. The background worker was added in Slice 5.
  - Tests (actual exit codes, 2026-11-28, `dotnet build EduHub.slnx -warnaserror` exit 0, 0 warnings):
    - Unit exit 0: 87 passed (49 existing + 31 earlier new + 7 new `OutcomeClassificationTests` theories for `IsOutcomeUnknown`).
    - Integration exit 0: 139 passed (114 existing + 25 in `Commerce/PaymentSlice4Tests.cs`). The hardening pass replaced the racy concurrency test with the gated one (net −1) and added: over-limit once per order with `UsedCount` at limit; adoption by order id; adoption of an expired unsaved order; adoption conflict → `RefundRequired`; open marker resolved on fulfilment; unknown create outcome keeps the order Pending and resumes with the same key and parameters; session created but not saved records a marker with the session id; gated race → `ConflictException` with no trace.
    - Architecture exit 0: 2 passed.
    - Transitive audit: `dotnet list EduHub.slnx package --vulnerable --include-transitive` exit 0, no vulnerable packages. The same check on each test project is also clean.
    - Build: `dotnet build EduHub.slnx -warnaserror` exit 0, 0 warnings.
    - Total 228 = 214 prior + 14 net. The 165 original baseline tests are unchanged and all pass. The one replaced test is the racy concurrency test from the 49 new Slice 4 tests.
  - Limitations carried forward (documented, not fixed in Slice 4):
    - Caller cancellation during Stripe create is not classified as unknown. The order stays Pending and expires naturally, so a session created at that moment can remain payable until Stripe's own timeout. Its payment is then adopted or flagged by webhook.
    - No Stripe session lookup API is called for an undeterminable outcome. Reconciliation depends on the open `CheckoutOutcomeUnknown` rows, which need the Slice 5 worker or manual review.
    - Stripe idempotency-key behaviour (24 h cache window and parameter matching) is assumed from Stripe's documentation and is not verified against live Stripe, since live calls are out of scope.
    - Rare double payment on one order is flagged `RefundRequired`, not refunded, until Slice 5.
    - Expiring a Pending order whose session may still be live is safe only because webhook adoption accepts an Expired order with no bound session. The gate is the webhook, not the expiry.
    - The over-limit path is a `CouponOverLimit` discrepancy with no automated refund. Coupon accounting for these uses requires review.
    - The concurrency test deterministically exercises the Pending-order race through the interceptor gate. It does not cover every SQL isolation interleaving.
    - Zero-priced lines are omitted from Stripe line items. The order total is still the server-calculated sum.
    - The API version is pinned by the SDK, not per request (`RequestOptions` has no `StripeVersion`).
    - Refund-required cases (second payment on a paid order, already-enrolled grant, adoption conflict) are stored as discrepancies. No refunds are issued until Slice 5.
  - Remaining for Slice 5 and later: background reconciliation worker, refund ledger and refund webhooks, enrolment reactivation on re-purchase, browser checkout controller, cart UI and payment polling. No migration is planned for Slice 4.
  - Decisions resolved in the hardening pass: the Pkcs/Xml advisories are fixed by patch-level pins (no major upgrade); over-limit uses are reported as `CouponOverLimit` discrepancies and not counted in `UsedCount` (no schema change). Still open: any future decision to count them via an approved schema change.

Slice 5 (code, tests and docs complete; test mode only; no live Stripe calls; the one migration `AddRefundReversalColumns` applied to `EduHub_Dev` on 2026-11-28 under conditional approval; ADR-0009 amendments 11–19). **Implemented and accepted for development (conditional, 2026-11-28).** Operational limitations are carried forward to final operational acceptance. Amendment 17 is accepted for current scope: if the deferral row cannot be written, the webhook returns the database error and Stripe's retries are the recovery path (see limitations). The runbook is `docs/operations/slice-5-recovery-runbook.md`. Migration artifacts: `docs/database/migrations/AddRefundReversalColumns.sql` (exact applied script), `AddRefundReversalColumns.idempotent.sql`, and the review note `AddRefundReversalColumns-review.md`.
- Refunds: `refund.created` and `refund.updated` are dispatched to the same path. Only `succeeded` refunds change money state. `failed`, `pending` and `canceled` are ignored. A refund that arrives before its payment is settled returns 409 (`PaymentEventDeferredException`), the delivery rolls back, and the refund is recorded as a `RefundDeferred` discrepancy. `PaymentRecoveryService` re-fetches open deferred refunds from Stripe on each worker pass and applies them once settled.
- Ledger: `OrderRefund` and `OrderItemRefund` are append-only. Allocation is proportional to immutable `PricePaid`, water-filled and capped at each line's remaining balance (`RefundAllocator`). Fee per share is `Round(share × PlatformFee / PricePaid)`, clamped to the share and remaining fee. A fully refunded line reverses its exact remaining platform fee. `CK_OrderItemRefund_Reversal` enforces that fee plus earning equals the refunded amount. The earlier remaining-weighted version was not approved and is replaced.
- Order state: `PartiallyRefunded` or `Refunded`, guarded by the order row lock and a conditional update on `RefundedTotal + amount <= Total`. Duplicate and re-identified refunds are recognised (`AlreadyApplied`).
- Enrolments: a full refund revokes that order's Active or Completed enrolments only. Partial refunds never revoke. Re-purchase reactivates the same enrolment row and relinks it to the new order. Completed status is kept. Refunds of older orders after a repurchase are flagged and do not revoke the new access.
- Discrepancies: `RefundOverBalance` and `RefundCurrencyMismatch` are added. A refund on a second payment intent for an order flagged `RefundRequired` returns `DuplicatePaymentRefund` and changes neither the order nor its enrolments. `RefundRequired` closes only when Stripe reports the payment intent fully refunded. Automated refund initiation is still deferred to W4-O1.
- Reconciliation worker: `PaymentReconciliationWorker` runs at startup and every 5 minutes. Each pass runs three steps in separate scopes: `ReleaseExpiredReservationsAsync`, then `RecoverDeferredRefundsAsync` and `ReconcileRefundRequiredAsync`. An exception in the first step skips recovery in that tick. It is controlled by `Commerce:ReconciliationEnabled` and disabled in the integration host.
- Checkout markers: the 24-hour limit on `CheckoutOutcomeUnknown` markers is removed. It was unreachable for open orders (31-minute window). Resumption is bounded by `ExpiresAtUtc > now`.
- Webhook responses (amendment 19): 200 for Processed and Duplicate, 503 for InProgress, 409 for deferred refunds, 400 for rejected payloads, 413 for bodies over 256 KB.
- Verification (2026-11-28):
  - Build: `dotnet build EduHub.slnx -warnaserror` exit 0, 0 warnings, 0 errors.
  - Unit exit 0: 102 passed (includes 12 `RefundAllocatorTests` and 3 `StripeRefundMappingUnitTests`).
  - Integration exit 0: 178 passed, 0 failed. This is the 175 baseline plus 3 durable-recovery regression tests (manual-review settlement, manual-review redelivery dedupe, correlation in `Detail`). Includes 29 in `Commerce/PaymentSlice5Tests.cs`, 8 in `Commerce/StripeWebhookControllerTests.cs`, and 2 Slice 4 D tests in `PaymentSlice4Tests.cs`.
  - Architecture exit 0: 2 passed.
  - Transitive audit: `dotnet list EduHub.slnx package --vulnerable --include-transitive` exit 0, no vulnerable packages in any project.
  - `dotnet ef migrations has-pending-model-changes`: no changes.
  - Totals: 282 (102 unit, 178 integration, 2 architecture). The 279 baseline is preserved; the 3 additions are new tests.
  - The earlier "259" figure was the previous Slice 5 total (99 unit, 158 integration, 2 architecture), not an independent baseline.
- Migration `AddRefundReversalColumns`: **applied to `EduHub_Dev` on 2026-11-28** under option (a), precondition that `OrderItemRefund` is empty. Review: `docs/database/migrations/AddRefundReversalColumns-review.md`.
  - The applied script is hand-written, not the EF-generated script. It adds an in-script empty-table guard, `GO` separators (the CHECK references columns added in the same batch), `SET XACT_ABORT ON`, and named defaults.
  - Scratch: empty table succeeds (history 1 row, 2 columns, CHECK present); one row is refused with nothing changed.
  - `EduHub_Dev` after apply: 9 history rows; reversal columns NOT NULL; `CK_OrderItemRefund_Reversal` present; `OrderRefund` and `OrderItemRefund` 0 rows; no pending model changes.
  - Options (b) and (c) were rejected. Any future populated `OrderItemRefund` needs its own approved backfill policy.
  - One unexplained tooling failure: a first `sqlcmd -i` apply attempt returned `-E and -U/-P are mutually exclusive` and did not run. A check confirmed no change. A retry via stdin succeeded. The cause is not known.
- Limitations carried forward:
  - **Amendment 17, failed deferral-row write (accepted for current scope).** If writing the `RefundDeferred` row itself fails, the webhook returns the database error (500) and Stripe's retries, or a manual Dashboard resend, are the only recovery for that delivery.
  - Missed checkout events are not re-fetched from Stripe. Recovery depends on Stripe retries or a manual resend. The reconciliation worker does not poll `Pending` orders. Accepted for current scope; the runbook §3 records it.
  - Migration reproducibility: the applied script, the EF migration and the idempotent script produce equivalent columns, CHECK and history on scratch databases. Default constraint names differ (the applied script names them). The EF and idempotent paths have no empty-table guard, and a populated `OrderItemRefund` needs an approved backfill policy before either is used.
  - Operational alerting and monitoring are deferred to final operational acceptance. Slice 5 adds no alerting, dead-letter queue or broker; the only signals are the log lines in runbook §10.
  - Deferred refunds are re-fetched every 5 minutes. After 24 hours they move to `RefundDeferredManualReview`, which stays open and is still re-checked. Each pass logs a warning. There is no dead-letter queue or alert, so a refund whose payment never settles needs an operator to read the logs or query the table.
  - A failing expiry step skips recovery in the same worker tick.
  - Refunds for `RefundRequired` cases are not automated. An operator must issue them in the Stripe dashboard until W4-O1 is approved.
  - Allocation fee rounding per line is deterministic, but per-line splits can differ by minor units from an exact proportional split.
  - Stripe Refund and PaymentIntent lookups are only used on the recovery and reconciliation paths. Orders whose checkout outcome is unknown are not looked up in Stripe.
  - `OrderItemRefund` must stay empty for the applied migration's guard. Legacy-row handling is not defined; any populated table needs an approved backfill policy first.
  - The concurrency test relies on the no-op row lock in a transaction. It is verified on LocalDB only.
  - `RefundAllocator` has no explicit guard for zero `PricePaid`. A zero-priced line has zero remaining, so it never receives a share, and the division is unreachable.
  - Refund-required cases are not refunded automatically. An operator must issue refunds in the Stripe dashboard until W4-O1 is approved.
  - Worker tests poll the database through `StartAsync`/`StopAsync`, because `RunOnceAsync` is internal and the integration project has no `InternalsVisibleTo`.
  - (Resolved in Slice 6) Browser checkout controller, cart UI and payment polling now exist.

Slice 6 (code, tests and docs complete; test mode only; no live Stripe calls; no migration added in this slice; `EduHub_Dev` migration history matches the Slice 5 apply record (see Slice 5 notes); conditionally accepted for development (2026-11-28); seven target-size control groups below the 44 px standard are deferred to the consolidated accessibility audit, see "Browser verification" below and `docs/verification/slice-6/verification-report.md`). Design: `docs/design/missing-screens.md`, section "Slice 6" (S6-01 to S6-07, proposed; no Figma screens exist for these).
- Pages: `CartController` (`/cart`: view, add, remove, coupon apply and remove; antiforgery on POSTs; StudentOnly). `CheckoutController` (`POST /checkout` returns 303 to the Stripe session URL, or redirects to success for a zero total; on failure redirects to the cart with the unavailable message and keeps the cart; `/checkout/success` and `/checkout/cancel` show status for an owned order only). `OrdersController` (`/orders` paged; `/orders/{receipt}` printable receipt with refund status; `/orders/{receipt}/status` JSON with `Cache-Control: no-store`). All ownership is enforced in the service predicates (`OrderService.FindOwnedOrderIdAsync`, `GetOwnedStatusAsync`, `ListOwnedOrdersAsync`); unowned records return 404.
- Cart is cleared only when the order is Paid (FR-PAY-09). Order and session creation remain separate transactions, unchanged from Slice 4.
- Client: `wwwroot/js/modules/checkout-status.js` polls every 2 s with a 60 s timeout, three consecutive failures show a network error, and it announces through `role="status"`. `receipt-print.js` wires the print button. Styles are in `wwwroot/css/eduhub-commerce.css`; print styles hide navigation.
- Sidebar: Cart and Orders links added to the Student workspace. Add-to-cart added to `Qa/NotEnrolled.cshtml` (see limitations).
- Test host: `EduHubWebFactory` sets Stripe test-mode placeholders (`sk_test_placeholder_not_a_real_key`, `whsec_placeholder_not_a_real_secret`, `https://eduhub.test`) and replaces `IPaymentGateway` with `Fakes/FakePaymentGateway.cs`. No real key is used. The fake never calls Stripe.
- Verification (actual exit codes, 2026-11-28):
  - `dotnet build EduHub.slnx -warnaserror`: exit 0, 0 warnings, 0 errors.
  - Unit: exit 0, 102 passed.
  - Integration: exit 0, 191 passed, 0 failed (178 baseline plus 13 new in `Commerce/CommerceUiTests.cs`). The 13 cover: anonymous redirects to login; add-to-cart rejected without a token (400); add-to-cart with a token; empty-cart state; checkout 303 with the cart kept; provider failure keeps the cart and shows the message; zero-total 100% coupon reaches Paid without the provider; success page polling markup; expired cancel page; 404 for other students' receipt, status and checkout pages; owned status JSON with `no-store`; owned receipt; orders list shows only own orders.
  - Architecture: exit 0, 2 passed.
  - Transitive audit: `dotnet list EduHub.slnx package --vulnerable --include-transitive` exit 0; no vulnerable packages in EduHub.Data, EduHub.Services or EduHub.Web.
  - Total at the first pass: 295 = 282 baseline + 13 new. Baseline 282 preserved. Later totals are in "Browser verification".
- Browser verification (2026-11-28, scratch DB `EduHub_Slice6Verify_*`, fake gateway, dropped afterwards; `docs/verification/slice-6/verification-report.md`):
  - Defects fixed: D5 cart not cleared after a webhook-confirmed Stripe payment (`PaymentSettlementService.FulfilCoreAsync`; test `Paid_session_removes_purchased_course_from_cart_and_clears_applied_coupon`). D6 receipt badge raw enum name (test `Owned_partially_refunded_receipt_shows_readable_status_label`). D7 login validation showed no message text (`validation.js` now writes the browser message into each `data-valmsg-for` span; verified in browser at 390). D8 receipt overflow at 390 (`mx-0`; browser re-check passed). D9 toggler 33 px at 768 and missing `aria-expanded` (CSS and `site.js` fixed; re-check passed). D10 drawer close button did not close (missing `data-bs-target`; 60 px; re-check passed). D11 receipt-number links 22 px tall (CSS to 44 px; re-check passed). D13 workspace top bar: a long receipt number pushed Sign out 3 px past 390 px (`.eh-workspace-topbar nav { min-width: 0; }` in `eduhub-components.css`; re-check passed). Earlier fixes D1 to D4 are in the report.
  - Browser checklist complete (2026-11-28): logged-in empty cart at 390, 768 and 1440; NotEnrolled at 768 and 1440; expired order; keyboard walkthrough of cart, checkout (fake gateway, order 7 reached Paid) and orders; toggler and drawer close; footer (public layout); receipt and sidebar target sizes; print view; fresh paid receipt; `/orders` console (0 messages); D8 to D11 and D13 re-checks; rejected second coupon; checkout success, cancel and expired states; login validation at 390; login console 0 messages.
  - Checkout provider failure: automated evidence only (integration test `Checkout_provider_failure_keeps_cart_and_shows_error` in `Commerce/CommerceUiTests.cs`). Not reproduced in the browser.
  - Conditional acceptance: Slice 6 is accepted for development with the seven deferred target-size groups below. The user approved deferring them to the consolidated application-wide accessibility audit. The 44 px project standard is unchanged. Full WCAG 2.2 conformance is not claimed; target measurements alone do not establish it.
  - Deferred target-size groups (below the 44 px standard; all at least 24 px, so WCAG 2.2 AA SC 2.5.8 is met): NotEnrolled "Enrol for free" and "Add to cart" (33 px); "Print receipt" (33 px); cart "Remove" (29 px); cart "Apply" and "Continue to secure payment" (33 px); cancel page links (33 px); brand "EduHub" link in footer, drawer and sidebar (32 px); login "Remember me" (24 px). Deferred to the consolidated accessibility audit; not changed.
  - Final automated results: build `-warnaserror` exit 0 (0 warnings); Architecture 2 passed, exit 0; Unit 102 passed, exit 0; Integration 194 passed, exit 0 (run after the components CSS change). Total 298. `dotnet list EduHub.slnx package --vulnerable --include-transitive`: no vulnerable packages.
  - Cleanup completed: harness stopped via `stop.flag`, ports 5187 and 5188 closed; scratch DB `EduHub_Slice6Verify_80a687b92c4845aaa1eb5a9b621c4f0a` dropped (`EduHub_Dev` untouched); temporary harness, reset tool, state, credentials, logs and baseline files deleted; `.playwright-mcp/` and `screenshots/tmp-probe.png` deleted. The `EduHub_Dev` baseline comparison (9 migration rows, 34 tables, all row counts identical) was checked before cleanup.
- Limitations (genuine):
  - No public catalog or course page exists. Add-to-cart is reachable only from the not-enrolled page (`Qa/NotEnrolled.cshtml`), so a student cannot browse and buy from a catalog yet.
  - Responsive and browser checks: complete at 390, 768 and 1440 px (see "Browser verification"). Open items are the target sizes listed there, below the 44 px project target. Slice 6 is conditionally accepted for development; the deferred items carry forward to the consolidated accessibility audit. This slice does not by itself complete the Stripe milestone. Slice 7 is pending external verification (see Slice 7 notes).
  - Pagination on `/orders` uses an inline pager, not the course-specific `PagerViewModel`.
  - Missed checkout events are still not re-fetched from Stripe (carried from Slice 5).
  - Open items carried unchanged to final acceptance: amendment 17 failed-write case; alerting deferred; W4-O1 automated refunds deferred; the unexplained `sqlcmd -i` error; EF 10622 on `CartItem.Course` and `OrderItem.Course` (accepted under Option C); the `OrderItemRefund` backfill policy.
  - The receipt is an HTML print view, not a PDF. The approved certificate library is not involved in this slice.

## Stripe Slice 7 (test-mode Stripe CLI walkthrough): accepted for the test-mode scope
- Code: the walkthrough itself has no code scope (approved plan section 10, item 7). One bounded correction was made on 2026-11-29 (below). Earlier slices were otherwise not reopened.
- Baseline verified 2026-11-29 (before the correction): build exit 0, 0 warnings; Architecture 2, Unit 102, Integration 194 passing (298 total); no vulnerable packages.
- Correction verified 2026-11-29 (`async_payment_failed`): `dotnet build EduHub.slnx -warnaserror` exit 0, 0 warnings, 0 errors; Architecture 2, Unit 102, Integration 203 passing, exit 0 (307 total = 298 baseline preserved + 9 new cases); `dotnet list EduHub.slnx package --vulnerable --include-transitive` exit 0, no vulnerable packages in Data, Services or Web.
- Correction (bounded, approved by the owner): `PaymentWebhookService.DispatchAsync` now routes `checkout.session.async_payment_failed` to `IPaymentSettlementService.ReleaseFailedPaymentAsync`. It runs inside the webhook transaction, so the `StripeEvent` inbox still gives idempotency. The session is correlated by `StripeSessionId`. An `order_id` metadata mismatch (`SessionMismatch` discrepancy, new kind, string column, no migration) releases nothing. Only a Pending order is expired, through the existing conditional `PendingOrderExpiry` path, so Paid, PartiallyRefunded and Refunded orders are never downgraded. An unknown session changes nothing. A success after a failure fulfils from Expired and re-consumes the coupon through the existing path. A failure after a success changes nothing.
- Regression tests (`PaymentSlice4Tests`): valid failure releases only its own hold; duplicate delivery releases once; unknown session no effect; Paid, PartiallyRefunded and Refunded not downgraded (theory); failure after success no effect; success after failure fulfils and re-consumes; metadata mismatch releases nothing and flags.
- Not covered by an automated test: a true concurrent success-versus-failure race on two connections. Safety relies on row-locked conditional updates in SQL Server READ COMMITTED (the status predicate is re-evaluated after the lock), which the existing tests exercise sequentially only. Carried forward to the final payment-security audit.
- Known pre-existing item, not changed: `FulfilCoreAsync` computes `wasExpired` from a stale snapshot, so a concurrent expiry can change the outcome label (`Fulfilled` vs `FulfilledAfterExpiry`). Financial and enrolment state is unaffected. Carried forward to the final payment-security audit (fix or formal acceptance).
- Pinned SDK: Stripe.net 53.2.0, API version `2026-11-18.endive`.
- Runbook: `docs/operations/slice-7-stripe-cli-walkthrough.md` (user-secrets setup with placeholders, `stripe listen` command, test-mode purchase, refund and revocation steps, evidence checklist). No credentials are recorded here.
- Resolved 2026-11-29: the external test-mode walkthrough was completed and accepted by the owner within the documented scope (see Residual limitations). Earlier "not yet verified" items (real event deserialisation at the pinned API version, signature validation, Checkout round trip, CLI API version) were exercised against a sandbox account; history is in the dated sessions below and in `docs/verification/slice-7/verification-report.md`.
- Resolved 2026-11-29: `checkout.session.async_payment_failed` is now dispatched (see the correction above).
- Still open (carried forward): W4-O1 automated refunds deferred; alerting deferred; missed checkout events not re-fetched; 44 px target-size exceptions (Slice 6) carried to the consolidated accessibility audit; the `OrderItemRefund` backfill policy.
- Final acceptance record (2026-11-29, docs-only checkpoint; the 307 tests were not rerun for this checkpoint, the last run is the one above): Prompt 18 completed within the test-mode scope; Slices 1–7 completed; external Stripe verification accepted by the owner; verification environment cleanup completed (verification app stopped, `EduHub_Verify_Slice7` dropped, temporary tools and listener secrets removed, `Stripe:Enabled=false`, test secret key kept in User Secrets); `EduHub_Dev` matches its baseline. EF warning 10622 affects two required relationships to the soft-filtered Course entity: `CartItem.Course` and `OrderItem.Course`, both `NoAction`; accepted under Option C, with the M3 safeguards below.
- Stripe milestone: **accepted for the test-mode scope** (owner decision 2026-11-29). All 9 migrations are applied to `EduHub_Dev` (latest `20261128103819_AddRefundReversalColumns`, applied 2026-11-28, ADR-0009 amendment 13). `EduHub_Dev` payment tables hold 0 rows. Final verification: 307 tests (Architecture 2, Unit 102, Integration 203), 0 warnings, no vulnerable packages. **Test-mode scope only. Live-mode payment deployment is outside the accepted scope; no production/live readiness is claimed.** Not committed or pushed.

### Residual limitations (owner-accepted)
- M3: EF warning 10622 on `OrderItem`->`Course`. Queries that join through Course may omit lines of soft-deleted courses. Safeguards: `Course.IsDeleted` filter consistency probes (`QueryFilterProbeTests`) and snapshot columns on `OrderItem` (`CourseTitle`, `PricePaid`), so settlement and refunds do not rely on the join.
- L1: no automated two-connection test of success versus async failure; reasoned from the conditional-update design.
- L2: the `wasExpired` outcome label uses a stale snapshot. Cosmetic, no financial effect.
- L3: the plan's "31 minutes" is the order window from creation; the Stripe session lives about 30.5 minutes (`ExpiresAtUtc`).
- Learning history was verified at database level (rows inserted directly), not through an end-to-end workflow.
- `stripe events resend` proves duplicate protection only. First-time delayed refund processing is covered by automated tests only.
- Test-mode basis: `cs_test_` session ids, `livemode:false` on the events and sessions read, the sandbox account, and the gateway's rejection of live-mode events. The `pi_` prefix is not used as proof. Order 4 Stripe read-back and account-level livemode were not verified.
- Deferred: Stripe Connect, automated instructor payouts, refund initiation UI, operational alerting, dead-letter infrastructure, missed-event re-fetch.
- Session 3 (2026-11-29, test mode, `EduHub_Verify_Slice7` only): Order 3 repurchase verified (Paid, 25.00 / 20% / 20.00 / 5.00, Enrolment 1 reactivated, no duplicate). Learning history baseline recorded and preserved through a full refund (Order 3 Refunded, Enrolment 1 Revoked). Fictional curriculum and progress were inserted directly (no application service records progress). Older-refund replay did not affect the newer enrolment. The newer-purchase protection end-to-end check was completed in Session 5 (Order 4). See `docs/verification/slice-7/verification-report.md`.
- Session 5 (2026-11-29, test mode, `EduHub_Verify_Slice7` only): Order 4 repurchase completed by the owner's manual test-card payment. Webhook `checkout.session.completed` `evt_1Uh7Py2Fb7EFJ7bwdEkcCCDY` processed (1 attempt). Order 4 Paid, 25.00 USD, PaymentIntent `pi_3Uh7Px2Fb7EFJ7bw04zBQyb`, snapshot 25.00 / 20% / 5.00 platform fee / 20.00 instructor. Enrolment 1 Active under Order 4, no duplicate, cart empty, LessonProgress unchanged (2 rows). Orders 2 and 3 remain Refunded with unchanged refund ledgers. Six older refund events replayed (duplicate-event protection only; no state change). The newer-purchase protection is verified by the database state and the replay, and by the automated test `Refund_of_an_older_order_after_repurchase_does_not_revoke_the_new_access`. Limits: Stripe API read-back for Order 4 unavailable (permission classifier blocked the local test key read); account-level livemode not verified directly; learning-history check is database preservation only. Cleanup: temporary reset utility and raw secret-bearing output removed; `.tmp-keep/slice7/` directory could not be removed while locked (empty; remove manually). `EduHub_Dev` re-checked read-only and matches its baseline. Owner accepted the Slice 7 walkthrough for this test-mode scope on 2026-11-29. Cleanup completed: `.tmp-keep/slice7/` removed (confirmed absent at the closure checkpoint); the verification database `EduHub_Verify_Slice7` dropped after row counts were saved. Not committed or pushed at Session 5; the local checkpoint commit is recorded separately below. See the Session 5 section of `docs/verification/slice-7/verification-report.md`.

## Instructor course curriculum builder (code complete; integration-tested)
- Scope delivered: create, rename and delete sections; add, edit and delete lessons (title, description up to 5000 chars, duration 1 s to 12 h, free-preview flag, https video URL up to 2048 chars); reordering by native HTML5 drag-and-drop plus form-post move buttons (move buttons stay within a section); course preview page.
- Ordering: the browser posts the complete section and lesson layout as JSON to `SaveLayout`. The service validates it in one transaction and rewrites `OrderIndex` 0..n-1. Duplicate ids return 400, unknown ids return 404, and a layout that omits current items returns 409 (stale window). Nothing is written on any failure.
- Authorization: `InstructorAreaController` with the InstructorOnly policy; `CourseService.GetOwnedAsync` for ownership, with 404 for other instructors' courses (no IDOR disclosure). Only Draft courses can change their curriculum.
- Files: `EduHub.Services/Curriculum/` (`CurriculumService`, `ICurriculumService`), `EduHub.Web/Areas/Instructor/Controllers/CurriculumController.cs`, views in `Areas/Instructor/Views/Curriculum/` (`Index`, `Preview`, `_SectionCard`, `_LessonRow`, `_LessonFields`), `wwwroot/js/modules/curriculum-builder.js`, `wwwroot/css/eduhub-curriculum.css`.
- Tests: `tests/EduHub.Tests.Integration/Curriculum/CurriculumBuilderTests.cs` (17 tests; the last 3 cover lesson and section delete with video rows and blobs, and a Processing video blocking delete): ordering persistence across sections, delete with compaction, duplicate/unknown/stale layouts rejected with no writes, cross-course lesson ids rejected, missing antiforgery token rejected, cross-instructor access and reorder returns 404 with no change, unapproved instructor denied, published course rejects changes, zero duration and non-https video URL rejected, unknown lesson delete returns 404, out-of-range move is a no-op and invalid delta is rejected.
- Schema: `Lesson.Description` added (entity, configuration, migration `20261127195905_AddLessonDescription`: nullable `nvarchar(max)`, max length 5000). Migration reviewed; **applied to `EduHub_Dev` 2026-11-28** with the Stripe chain.
- Shared-layout fix: `_WorkspaceLayout` now renders the child page's `Styles` section. Without it, every builder request returned 500.
- Deferred (documented, not implemented in this task):
  - Submission for review (W2-12): the preview says submission is not available yet.
  - Bulk upload (W2-17): excluded because it needs paid Blob storage operations, which the user ruled out for this task.
  - Video upload (W2-08).
  - Lesson deletion is a hard delete. Progress and enrollment references do not exist yet and will need revisiting when W2/W3 add them.
- Known limitations:
  - Staleness is detected by layout coverage, not by a row version. Two concurrent edits that keep the same id set (for example two renames) are not detected.
  - A failed form post redirects with an error message and loses the typed form values.
  - Playwright checks at 390, 768 and 1440 px and a Figma comparison are not done yet.
  - The nested layout renders the builder's stylesheet link in `<body>`, not `<head>`. This is a minor deviation.
  - The IW-NEW-02 proposed design for this screen (`docs/design/missing-screens.md`, ~lines 751–960) is not yet written up as documentation for the unavailable parts.

## Video storage and upload (Milestone B; partial)
Status: **in progress.** Not complete. Nothing has been run against real Azure, and no billable resource was created.

Done:
- Storage abstraction `IMediaStorage` and `AzureBlobMediaStorage` in `EduHub.Data/Storage/` (Azure.Storage.Blobs 12.30.2). It is in Data, not Services, because Data cannot reference Services; this deviates from plan W2-04.
- Options `MediaOptions` (section `Media`). Holds no secrets. `ConnectionString` is for Azurite only. `AccountUri` is for production with a host-registered `TokenCredential`.
- Containers `uploads` and `videos`, both private (the blob adapter never changes access levels). The plan's `videos-raw` and `thumbnails` names are not used; **needs confirmation**.
- Upload SAS is write-only and single-blob (ADR-0007). Read SAS uses fixed windows (ADR-0008): user delegation key in Azure, account key under Azurite. Read URLs are shareable within their window (AD-02).
- Entity `VideoAsset` (one per lesson; status AwaitingUpload, Uploaded, Processing, Ready, Failed, Abandoned), Fluent configuration with check constraints, unique `LessonId`, `NoAction` FK, `rowversion`.
- Migration `20261127203051_AddVideoAsset`: reviewed by reading; **applied to `EduHub_Dev` 2026-11-28** with the Stripe chain.
- Lesson and section delete remove the video rows first (`DetachVideosAsync`). They refuse while a video is Processing. Blobs are deleted after commit (`DeleteBlobsAsync`, best effort). Covered by 3 integration tests with per-row assertions.
- Pure rules `EduHub.Services/Media/VideoRules.cs`: declared-type allowlist (video/mp4, video/webm), magic-byte check (MP4 `ftyp` at offset 4, WebM EBML header), server-generated blob names (GUID plus fixed extension), playback window math. Covered by 17 unit tests.
- Test support: `RecordingMediaStorage` fake; the factory disables the worker and sets `Media:ConnectionString` to `UseDevelopmentStorage=true` (client construction does not connect).

Pending (not yet written):
- `IVideoUploadService` (Begin, Complete, Status, Replace/Delete), `IPlaybackService`, `IVideoProcessingService`.
- `IVideoProcessor` with `FakeVideoProcessor` (tests) and `FfmpegVideoProcessor` (`Services/Integrations`, ArgumentList only, path from `Media:FfmpegPath`). FFmpeg packaging is AD-01 and is **not decided**.
- `VideoProcessingWorker : BackgroundService`, gated by `Media:WorkerEnabled`. Single worker. Stuck Processing re-queued after 30 minutes.
- Replacement path: remove old blobs after commit, following the delete pattern.
- Web: Instructor `VideoController` (Begin/Complete/Status JSON, antiforgery, InstructorOnly), `PlaybackController` at `api/lessons/{lessonId}/stream`, `video-upload.js` (progress, retry, failure messages), lesson-row UI.
- Development configuration: a `Media` section in `appsettings.Development.json` is not yet verified. Curriculum resolves need `Media` configured or they throw on first use.
- Tests: Azurite-gated integration tests (Xunit.SkippableFact) for unauthorised uploads, invalid files, upload failure, expired SAS returning 403, state transitions and retries with the fake processor; a `Category=Ffmpeg` test skipped when ffmpeg is missing.
- Production guide: Storage account, managed identity with user-delegation SAS, CORS for PUT to `uploads`, private containers, no account key in configuration.

Open decisions (need the owner):
1. Container names (`uploads` / `videos` vs the plan's names).
2. AD-01 FFmpeg packaging. Default proposal: interface and fake now, FFmpeg deferred.
3. Upload size cap. Current value 1 GiB (`MaxUploadBytes`).
4. Approval to apply `AddVideoAsset` and `AddLessonDescription` to `EduHub_Dev`.

Known limitations (by design or not yet fixed):
- Enrolment check for playback is pending W2-10. Playback is currently Ready assets only, with owner and Admin access, and free preview on Published courses.
- Azure cannot enforce size on a PUT. Size and content are checked on Complete. A mismatch returns 409 and leaves the status unchanged. Invalid magic bytes delete the raw blob and set Abandoned.
- Shareable read URLs within their window (AD-02).
- Orphan upload blob: a PUT that lands after its row was deleted leaves a blob. The write-only SAS expires, but nothing sweeps it yet.
- A replaced Ready video is unplayable until the new one is Ready.
- Single worker only.

## Enrolment, Q&A, announcements and observers (code complete; integration-tested; migration awaiting approval)
- Observer infrastructure (ADR-0006): `IEventPublisher` dispatches after commit, sequentially, with per-observer failure isolation (failures are logged and swallowed). Observers are scoped. `NotificationObserver` is the only writer of `Notification` rows.
- Event names follow architecture §2: `EnrollmentCreated`, `QaAnswerPosted`, `AnnouncementPublished`. The plan's names (`StudentEnrolled`, `QuestionAnswered`, `AnnouncementPosted`) are not used. `QaQuestionPosted` is published but has no observer, because `NotificationType` has no instructor-alert value.
- Tables follow the physical model (`Enrollment`, `Notification`, `QaQuestion`, `QaAnswer`, `Announcement`). Plan M08's `QaThreads` is not used.
- Free enrolment only: `EnrollFreeAsync` returns NotFound for missing or unpublished courses, Forbidden for the course's own instructor, and ValidationException for paid courses. Client-submitted prices are ignored. Repeat calls are idempotent. A race is resolved by re-reading after `DbUpdateException`. **Paid checkout is not built.**
- Q&A: students post questions only on Published courses where they hold an Active or Completed enrolment. Instructors need ownership (NotFound on mismatch). Admins can read and answer any course. Page size is clamped to 1..50, default 10. Migration-backed CHECK constraints are present.
- Deviation: `QaAnswer.AuthorUserId` references the identity user (not `StudentId`) so that an Admin can answer. **Admin answer UI is not built.** The Instructor area is InstructorOnly, and no Admin-area controller exists.
- Announcements: instructor create, edit and delete on owned courses. Notifications fire on create only. Edits do not re-notify. Delete is a hard delete. Students read only when enrolled.
- Notifications: UI for read and unread state is deferred to W3-04.
- Output encoding: student-submitted question text is rendered with Razor encoding. An integration test verifies that `<script>` and `<img onerror>` payloads are HTML-encoded on the instructor page.
- Migration `20261127213744_AddEnrolmentQaAnnouncements`: reviewed. Only `CreateTable`, `CreateIndex` and the matching `DropTable` calls; CHECK constraints present; the only cascade is `QaAnswer→QaQuestion`. **Applied to `EduHub_Dev` 2026-11-28** with the Stripe chain.
- Not verified: browser and responsive checks at 390, 768 and 1440 px, Figma comparison, and a visual check of the empty and error states.
- Tests: `tests/EduHub.Tests.Unit/Events/DomainEventPublisherTests.cs`; `tests/EduHub.Tests.Integration/Engagement/EngagementTests.cs` (enrolment idempotency, instructor and paid and draft rejection, cross-course IDOR, notification writes, pagination and clamping, XSS encoding over HTTP).
- Testing note: `CourseService` checks the ambient `ICurrentUser`, so service-level announcement tests set `IHttpContextAccessor.HttpContext` for each call.

## W1-06 catalog schema (code complete; migration awaiting approval)
- Entities: `Category` (self-parent, Slug unique), `Tag` (Name unique), `CourseTag` (composite key), `Course` (Code and Slug unique, `RowVersion`, soft delete, denormalised `AverageRating`/`ReviewCount`), `Section`, `Lesson`. Enums `CourseStatus` (0..4) and `CourseLevel` (0..2), stored as `tinyint`.
- Configurations in `src/EduHub.Data/Configurations/CatalogConfigurations.cs`. Only `CourseTag → Course` cascades; all other FKs are NoAction (physical-model §3).
- Soft delete: `Course` has `!IsDeleted`. `Section`, `Lesson` and `CourseTag` have matching filters, so EF reports no warnings.
- Migration `20261127193325_CatalogProfiles` (M02). Script `docs/database/migrations/002-CatalogProfiles.sql`; review in `docs/database/migrations/002-catalog-review.md`. The user approved applying M01 and M02 to `EduHub_Dev` in an earlier session. This document previously said "not applied", which was out of date. The application state was not re-verified in this session.
- Decision: money is `DECIMAL(19,4)` (physical model), not `decimal(18,2)` as the plan says. Recorded in the review.
- Verified: build 0 warnings and 0 errors; 8 new persistence tests pass (`tests/EduHub.Tests.Integration/Catalog/`), covering unique Code/Slug, price and status CHECKs, cascade limited to tags, NoAction course delete, soft-delete hiding.
- Open: partial unique index (one active course per instructor and title) not yet added; W1-07 next.

## W1-04 frontend foundation (in progress)
- Layouts: `_Layout` (root, skip link, `main#main` lives in child layouts), `_PublicLayout` (`Views/_ViewStart`), `_AuthLayout` (`Views/Account/_ViewStart`), `_WorkspaceLayout` (`Areas/_ViewStart`).
- Partials: `_PublicHeader`, `_Footer`, `_WorkspaceTopbar`, `_FlashMessages`, `_Alert`, `_EmptyState`, `_LoadingState`.
- ViewComponent: `WorkspaceSidebarViewComponent` (Student, Instructor, Admin nav per plan §2.3–2.5). Items without a route render disabled.
- CSS: `eduhub-variables.css`, `eduhub-base.css`, `eduhub-components.css`, `eduhub-responsive.css`. `site.css` and `_NavbarAuth.cshtml` removed.
- JS: `wwwroot/js/site.js` (progressive enhancement, `form[data-eh-loading]`). `validation.js` kept for the 7 auth/profile forms.
- Verified: `dotnet build` (0 warnings, 0 errors) and `dotnet test EduHub.slnx` (3 unit, 19 integration).
- Not yet done: Playwright checks at 390, 768 and 1440 px (needs a running app, which needs `EduHub_Dev`; the migration is not approved); Figma comparison for 1:306 and 1:6387; `libman.json` and local libraries (Video.js, Chart.js and others not in `wwwroot/lib`); no form uses `data-eh-loading` yet; Admin layout has not been compared with Figma 1:1413.
- Visual differences to report: Inter is not loaded locally; colours are observed from screenshots, not exported tokens; Instructor has no Figma (Student pattern applied); the Student dashboard content is not restyled yet.

## Pending tasks (execution order; details in phase files)
- **Phase 1 (W1):** W1-02 … W1-11
- **Phase 2 (W2):** W2-01 … W2-17
- **Phase 3 (W3):** W3-01 … W3-16
- **Phase 4 (W4):** W4-01 … W4-15, optional W4-O1…O3

## Blockers
| Blocker | Needed for |
|---|---|
| Owner approval of the plan | P0-01 |
| AD-07, AD-11 approval | W1-01 |
| Q-13, Q-11 | W1-06 |
| Q-07, A-15, Q-19, Q-14, AD-04 | W1-09/10 |
| Q-12, Q-23 (Q-04 and Q-22 decided in Stripe slice 1) | W2-03 |
| Later gates | listed per task in DECISIONS_REGISTER §B/C |
| Stripe `AddStripePaymentSchema` apply approval, plus user confirmation of legacy USD and zero-commission assumptions (verification complete) | Stripe slice 2 |
| Environment tool check (dotnet 10, LocalDB, Azurite, ffmpeg, Stripe CLI, node) not yet run | P0-01 |

## Decisions
- **Approved:** D-01 publish = submit for approval; D-02 iText 7+; D-03 .NET 10 LTS; D-04 FFmpeg pipeline + Blob/CDN.
- **Proposed, awaiting approval:** AD-01..AD-12, Q-01..Q-24 (defaults in DECISIONS_REGISTER), planning decisions PD-01..PD-08 (sequential execution, vertical slices, admin seeder instead of hashed HasData, design-proposal tasks, fake-first externals).

## Known limitations / document conflicts
- Instructor workspace has no Figma; Admin has one screen → docs-only proposal tasks W2-01, W3-16.
- Design tokens only partially extracted (Bootstrap defaults until refined).
- `migration-strategy.md` §3 is amended by PD-06 once approved.
- `architecture/README.md` claim that CLAUDE.md is graphify-only is outdated; project `CLAUDE.md` is authoritative.

## Next recommended action
0. Slice 5 is implemented and accepted for development (conditional). Operational limitations are carried forward to final operational acceptance: failed deferral-row write relies on Stripe retries (amendment 17); missed checkout events rely on Stripe retries or manual resend; alerting and monitoring are deferred; W4-O1 (automated refunds) is deferred. Open operator work: review `CheckoutOutcomeUnknown`, `CouponOverLimit`, `RefundRequired`, `RefundDeferred` and `RefundDeferredManualReview` rows using runbook §5–8. Slice 6 (browser checkout and polling) code and tests are complete (see Slice 6 notes); its responsive Playwright pass is pending. Slice 7 external walkthrough is pending (see Slice 7 notes).
1. (Done) `pending-chain.sql` GO-separator defect fixed and verified; see Stripe slice 2 notes. Optional before slice 3: XACT_ABORT rollback test on a scratch DB.
2. Run the curriculum builder in a browser (via the `run` workflow) and check responsive layout at 390, 768 and 1440 px; compare with the Figma design.
3. Finish W1-09/W1-10: `InitIdentityAndProfiles` is already applied to `EduHub_Dev`; complete its review sign-off, run the Mailpit and responsive checks, then mark complete.
4. Then W1-02 (Identity setup and roles); its scope is largely covered by the auth work above, so reconcile it against the plan before starting.
5. Carried over: `CourseServiceTests.cs` (ownership, draft editing, concurrency, summary) and controller tests for `CoursesController`.

## Environment (filled by P0-01)
Not yet verified.

## 2026-12-01 Instructor Settings recovery checkpoint

R06-UI.2F.2 and Hotfixes 01 and 02 passed owner manual acceptance. The recovery solution built with zero warnings and errors. All 391 tests passed (2 architecture, 283 integration, 106 unit, zero skipped). A read-only query confirmed 15 applied migrations in EduHub_Dev through AddInstructorNotificationPreferences. This checkpoint includes the shared account menu, password return navigation, account closure and notification preferences.

## Recovery audit and execution order, 2026-12-01

Evidence comes from the project requirements PDF, the original prompts on the owner's Desktop, the recovery source and tests, and the current Figma Course Learning (22:39539, 22:39693, 22:39849) and Create Course (18:56939) frames. The older frame IDs in the checked-in inventory have drifted.

| Prompt | Current implementation and dependency |
| --- | --- |
| 18 Payments | Checkout, orders, signed webhooks, settlement and refund handling exist. The existing Slice 7 report records owner acceptance in Stripe test mode. The recovery baseline includes the commerce regressions. No fresh external payment was performed. |
| 19 Student learning | Enrollment, ordered curriculum, private processed media, instructor Q&A and completion-row storage exist. My Learning is disabled. Start with enrollment-scoped video access, then build the learning library, player, validated watch progress, resume, private notes/bookmarks and completion observers. Preserve completion-only rows consumed by instructor analytics. Verify desktop, tablet and mobile with Playwright. |
| 20 Quiz and builder | Builder manages sections, lessons and resources. Implement section-final quiz authoring, all three question types, transactional grading and durable pass requirements before course completion. Follow with builder submission validation, review history and the Instructor sidebar footer. |
| 21 Reviews | Course rating/count fields exist. Implement eligible student submission/edit, moderation and unique helpful votes with consistent aggregates after progress is available. |
| 22 Certificates | Student certificates navigation is disabled. Issue once after lesson and quiz eligibility, snapshot the awarded details, render PDF and expose verification. |
| 23 Admin | Instructor applications, categories and learning paths have controllers. Course approvals, users and payments have disabled navigation. Connect submission to authorized review, publication and rejection. Add audited user and payment management while preserving historical records. |
| 24 Reports | Instructor analytics queries existing records. Admin sales reports and revenue analytics are disabled. Reconcile payment, refund and enrollment totals against the ledger by currency and reporting period. |
| 25 Security | Recheck cross-account isolation, authorization, private media, uploads, antiforgery, account closure, payment integrity and secret handling across the completed workflows. |
| 26 System verification | Keep existing regression baseline and add cross-role journeys from draft through sale, learning, quiz, certificate and refund. Verify responsive layouts and actual persistence. |
| 27 Deployment | Deployment decisions are documented. Validate release configuration, storage, secrets, backups, reviewed migrations and smoke tests against the selected target. Deployment acceptance is outstanding. |
| 28 Handover | Reconcile the requirements matrix against runnable evidence. Deliver setup, deployment and operations instructions, acceptance evidence and known limitations. |

The next database change must preserve historical enrollment and completion semantics. Review its additive SQL and verify a backup before applying it to EduHub_Dev.

Prompt 19 implementation started with Student/Learning/Video. The student policy and authenticated user ID restrict requests, and the query binds a ready asset to its lesson, course and active/completed enrollment before issuing a read-only, time-limited Blob URL. Previously issued URLs retain their existing expiration. The LocalDB HTTP integration test covers denial before enrollment, a read-only URL with no-store response after enrollment, and denial of new requests following revocation. Release regression passed 392/392 (2 architecture, 284 integration, 106 unit). Browser playback and the complete learning workflow remain open.

The Instructor sidebar already rendered the approved wording. Its footer now consumes the remaining vertical space above it in the expanded navigation. Responsive browser acceptance is outstanding.

## Prompt 19 student learning, 2026-12-01

The Student sidebar opens the enrolled course library. Free enrollment enters the course player. The responsive learning page uses Video.js 8.23.4 and authorized read-only Blob URLs, an ordered expandable curriculum, adjacent-lesson navigation, private timestamped notes, lesson bookmarks and resource downloads. Course progress counts persisted completions. Resume positions can move independently of completion credit. The server requires contiguous progress within the elapsed playback allowance before recording the 90% transition and publishing a lesson-completion notification. Enrollment writes are serialized and repeated completion requests produce one row and notification.

Reviewed migration 20261201164736_AddStudentLearning adds two tables plus their indexes and foreign keys. The development backup passed SQL Server RESTORE VERIFYONLY WITH CHECKSUM before application. A subsequent read-only history query confirmed 16 applied migrations. Historical completion rows and financial tables retain their existing schema.

Playwright drove the running Release application against private Azurite video and isolated LocalDB at 1440, 834 and 390 pixels. Browser checks covered collapse, adjacent lessons, unavailable media and viewport overflow at all widths. Desktop additionally exercised actual MP4 playback, pause, reload/resume, automatic completion, bookmarking and note creation, editing and deletion. Instructor footer checks passed in expanded desktop navigation and the mobile drawer. The compact tablet rail hides text as designed. Reviewed original Course Learning and Instructor frames. The signed URL integration uses HTTP only when the configured Blob endpoint is a loopback HTTP emulator and permission is read-only.

Targeted media and learning suite passed 23/23. Full Release regression passed 393/393 (2 architecture, 285 integration, 106 unit). Lesson percentage and course/certificate eligibility are separate; required quiz passes belong to Prompt 20.

## Prompt 20 quizzes, 2026-12-01

The curriculum builder supports one quiz per section and one final quiz per course. Approved instructors can configure a passing score, required status and weighted questions in their own drafts. The three question types are multiple choice, true/false and fill in the blank with accepted alternatives. Attempted quizzes preserve their grading definitions.

Students unlock section quizzes after finishing that section's lessons. The final quiz requires all lessons and all required section quizzes. Retakes preserve prior scores and passes. Submission records answers and the graded result in one transaction. Students receive explanations and correct answers after submission. The completion observer marks an active enrollment complete once all lessons and all required quizzes are passed. This supplies the eligibility record for certificate issuance in Prompt 22.

Browser acceptance covered Instructor authoring through both builder links and Student section and final attempts, failure, retake, question navigation, response retention and result explanations at desktop, tablet and mobile widths. Course publication was a fixture transition in an isolated database; Admin approval is still a separate milestone. Integration coverage includes all three graders, private answers before submission, course and enrollment ownership, duplicate submissions and one-time course completion.

The reviewed five-table AddCourseQuizzes migration followed a new verified copy-only backup. SQL Server rolled back the first application because sqlcmd lacked QUOTED_IDENTIFIER for filtered indexes. Verified the prior migration and absence of the Quiz table before applying with sqlcmd -I. Read-only verification confirmed 17 applied migrations through 20261201205136_AddCourseQuizzes. Final Release suite passed 394/394 (2 architecture, 286 integration, 106 unit).

## Prompt 21 reviews and ratings, 2026-12-02

Public course details show rating distributions, published reviews, helpful counts and review sorting. Enrolled students with at least 20% lesson completion can create or edit one review per course. Authors can remove their own reviews and administrators can moderate. Unique database constraints prevent duplicate reviews and votes. Review mutations recalculate catalog rating and count in the same transaction.

Playwright passed review creation and editing at 1440, 834 and 390 pixels and verified voting and moderation. The targeted integration test verified eligibility, ownership, duplicate votes, escaping and aggregate recalculation. Release regression passed 395/395. The reviewed AddCourseReviews migration added two tables after a verified checksum backup and brought EduHub_Dev to 18 migrations.

## Prompt 22 certificates, 2026-12-02

Course completion triggers idempotent issuance. The certificate also issues on first authorized access for eligible historical completions. Issuance checks lesson completion and required quiz passes and stores the recipient, course, instructor and completion date as a snapshot. Public verification returns only recipient, course, completion date and validity. Revoked enrollment stops verification and download.

PDFs render on demand with iText Community 9.5.0 and its Bouncy Castle adapter. iText is dual-licensed, and deployment must use an AGPLv3-compliant distribution or a commercial license. See https://itextpdf.com/how-buy/AGPLv3-license. PDF verification exercised a Latin-script fixture. Configure Certificates:PublicBaseUrl with the public HTTPS origin to enable LinkedIn profile sharing.

Playwright passed certificate preview at 1440, 834 and 390 pixels, PDF download, guest verification and LinkedIn destination generation. The downloaded PDF rendered as one page and contained all snapshot fields. The integration test covered unauthorized and incomplete requests, required quizzes, concurrent issue, invalid codes and PDF output. Release regression passed 396/396. A verified checksum backup preceded the reviewed additive migration, bringing EduHub_Dev to 19 migrations.

## Prompt 23 administration, 2026-12-02

Instructors submit complete drafts from the course editor and can reopen rejected drafts for revision and resubmission. Admins review the course and curriculum, approve or reject with a reason, and unpublish. Decisions use row-version validation and record actor, timestamp and reason. The public catalog continues to enforce Published status.

The Admin workspace has database-backed dashboard counts, course approval and user filtering, protected account deactivation and reactivation, payment transaction and refund history, category and subcategory creation, tag creation and rename, and an audited commission setting for new orders. Refund initiation uses Stripe Dashboard and the existing verified webhook reconciliation. Historical order lines retain the commission and earnings recorded at purchase.

Playwright verified submission, rejection, revision, resubmission, approval, public visibility, account access changes and Admin pages at 1440, 834 and 390 pixels. A verified checksum backup preceded the reviewed audit and platform settings migration. EduHub_Dev has 20 applied migrations.
Final Release regression passed 397/397 (2 architecture, 289 integration, 106 unit).

## Prompt 24 reporting, 2026-12-02

Admin Sales Reports and Revenue Analytics use settled order and confirmed refund records, shown by currency and UTC period. Gross sales use the original settlement day. Refunds and earnings reversals use ledger dates. Course sales use order-line price snapshots and allocated refunds. Completion measures active or completed enrollments originating in the selected period. Engagement counts distinct students completing lessons by day and total completed lessons.

Reports include date filtering, accessible data tables, Chart.js and a daily settlement CSV. The Instructor trend charts use the same renderer while retaining existing owner-scoped queries. An isolated fixture verified multicurrency calculations, refund-day attribution, net earnings and engagement. Playwright passed the Admin reports at 1440, 834 and 390 pixels, including all five chart groups, CSV content and the empty period. Full Release regression passed 398/398. No database migration was required.

## Prompt 25 security audit, 2026-12-02

The read-only ASVS review and prioritized regression backlog are in docs/testing/security-audit.md. The review identified trusted public-origin configuration and the production media path as deployment blockers. The NuGet audit reported no matching advisories in the configured feeds. No application source changed during this milestone.

## Prompt 26 system validation, 2026-12-02

The combined Release suite passed 398/398 and the local Playwright regression passed learning, reviews, certificates, administration and reporting. Added the test report, defect register, requirement coverage and manual acceptance checklist under docs/testing. The hosted smoke test and full accessibility review remain open.

## Prompt 27 release preparation, 2026-12-02

Published the framework-dependent Release package locally and verified startup in Production mode. Liveness and SQL readiness passed with seeding and migration disabled. Added a readiness integration test, bringing Release regression to 399/399. The Azure deployment guide records indicative resource costs, configuration, migration, backup, monitoring, rollback and hosted acceptance. GitHub Actions builds and packages the application. Azure provisioning and cloud smoke testing remain pending approval and production prerequisites.

## Prompt 28 graduation handover, 2026-12-02

Updated the README with reproducible development and Release instructions. The handover documents roles, architecture, patterns, current Mermaid diagrams and local browser evidence. The requirements traceability matrix now records the implemented state and staging gaps. Final verified baseline is 399 Release tests and 20 EduHub_Dev migrations. Hosted acceptance remains open.

## Final graduation acceptance, 2026-12-02

The acceptance matrix and demo instructions are in docs/FINAL_ACCEPTANCE.md. The final Release build returned zero warnings and errors and 400 tests passed (2 architecture, 292 integration, 106 unit). The separate EF10622 probes passed 3/3 and the development migration count stayed at 20. The local demo uses a fresh LocalDB database and private Azurite container. The pass also added the notification inbox, a student dashboard progress summary, safe draft deletion, and currency-specific period net revenue. The exact external settings, approvals and infrastructure are in docs/deployment/FINAL_READINESS_CHECKLIST.md. Hosted acceptance, full Figma parity and bulk course video ingestion remain open.

## Graduation media follow-up, 2026-12-02

Added per-section bulk video ingestion, progress and failure feedback, durable single-upload processing states, protected Admin previews and enrollment-authorized student posters. The existing processor, video records and Blob adapter remain the shared path. FFmpeg measures duration, generates the poster and compresses to MP4. A failed replacement preserves the previous ready asset. Successful replacement and removal clean up detached objects after commit with reference checks.

Playwright verified a mixed bulk batch (two ready, one failed), successful and failed replacement, Admin preview, enrollment authorization and actual Video.js playback in private Azurite storage. The Instructor control remained usable at 1440, 834 and 390 pixels. Release build passed with zero warnings and errors, targeted integration passed 31/31 and the full Release suite passed 402/402. EF Core reported no schema changes. EduHub_Dev remains at 20 migrations.

The technology substitutions and targeted Figma scope are recorded in the requirements matrix. Hosted authoring is opt-in and still requires real Azure staging validation. The exact configuration and prerequisites are in docs/operations/media-authoring.md and the deployment readiness checklist.
