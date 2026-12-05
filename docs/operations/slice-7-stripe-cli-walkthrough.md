# Stripe Slice 7: Test-Mode Stripe CLI Walkthrough (local runbook)

Status: **external verification pending.** This runbook is for the owner to run locally. No credentials are requested or stored in chat. Use Stripe **test mode** only. Do not create live charges, live refunds or live resources.

Scope: prove that the real Stripe test account and Stripe CLI deliver the events EduHub handles, that the pinned SDK API version deserialises them, and that fulfilment, refunds and revocation behave end to end. Automated tests already cover the logic with a fake gateway and locally computed signatures; this walkthrough covers the external contract only.

## 1. Prerequisites

| Item | How |
|---|---|
| Stripe account in **test mode** | Stripe Dashboard, toggle **Test mode** on |
| Stripe CLI | Install from https://docs.stripe.com/stripe-cli, then run `stripe login` (interactive; run it yourself) |
| Trusted local HTTPS certificate | `dotnet dev-certs https --trust` (one time) |
| Dev database | `EduHub_Dev` already has all nine migrations applied. **Do not apply new migrations.** Keep `Database:AutoMigrate` false (it is false in `appsettings.Development.json`). |
| Dev admin seed | `Seed:AdminEmail` and `Seed:AdminPassword` already exist in user-secrets |

Pinned SDK: `Stripe.net` 53.2.0, API version **`2026-11-18.endive`**. The CLI must send events in that version. Check `stripe listen --help` for an API version flag on your installed CLI version before step 4.

## 2. Local configuration (user-secrets, run from `src/EduHub.Web`)

Replace the angle-bracket placeholders with your own values. Do not paste them into chat, documents or commit messages.

```bash
cd src/EduHub.Web
dotnet user-secrets set "Stripe:Enabled" "true"
dotnet user-secrets set "Stripe:SecretKey" "<sk_test_... from Dashboard > Developers > API keys>"
dotnet user-secrets set "Stripe:PublicBaseUrl" "https://localhost:7021"
dotnet user-secrets set "Stripe:WebhookSecret" "<whsec_... printed by stripe listen, see step 4>"
```

Notes:
- `SecretKey` must start with `sk_test_` or `rk_test_`, or startup fails (`StripeOptionsValidator`).
- `PublicBaseUrl` must be an absolute `https://` URL, or startup fails. Use the `https` launch profile (port 7021), not `http`.
- Keep `Stripe:AllowApiVersionMismatch` at `false`. Use it only if the CLI cannot emit the pinned API version (ADR-0009 amendment 5). If you do, record the CLI version and reason in the verification log before continuing.
- `Commerce:Currency` is `USD` and `Commerce:CommissionPercent` is `20` (defaults in `appsettings.json`).

## 3. Start the app

```bash
dotnet run --project src/EduHub.Web --launch-profile https
```

The app should start with no startup-validation error. A validation error means a secret or URL in step 2 is wrong. Fix it and restart.

## 4. Forward webhooks with the Stripe CLI

In a second terminal:

```bash
stripe listen --forward-to https://localhost:7021/webhooks/stripe \
  --events checkout.session.completed,checkout.session.async_payment_succeeded,checkout.session.expired,refund.created,refund.updated
```

- The CLI prints a `whsec_...` signing secret for this session. Copy it into `Stripe:WebhookSecret` (step 2), then restart the app.
- If your CLI does not trust the local certificate, use the CLI's skip-verify option for local HTTPS only (check `stripe listen --help`).
- Add `checkout.session.async_payment_failed` to `--events` to exercise the failure path. It is handled as of 2026-11-29: it expires the Pending order for that session and releases its coupon hold. Card-only sessions should rarely produce it.

## 5. Test-mode purchase and fulfilment

1. Sign in as a Student (create one through `/Account/Register` if needed, using a throwaway test email).
2. Add a course with a price of at least USD 0.50 to the cart. Apply a test coupon if one exists.
3. Check out. You are redirected to Stripe-hosted Checkout (test mode).
4. Pay with Stripe's public test card `4242 4242 4242 4242`, any future expiry, any CVC, any postcode.
5. Expected: the browser reaches `/checkout/success`, the status poll reports **Paid**, the cart is cleared, enrolment is **Active**, and the webhook log shows `checkout.session.completed` processed with HTTP 200.
6. Re-send the same event from the Dashboard or with `stripe events resend <evt_id>`. Expected: 200, no second enrolment, no second coupon consumption.

## 6. Test-mode refund and revocation

1. From the Stripe Dashboard (test mode), or with `stripe refunds create --payment-intent <pi_id>`, refund the full amount.
2. Expected: `refund.created` (and `refund.updated`) return 200. The order becomes **Refunded**. The enrolment from that order becomes **Revoked** with reason "Order fully refunded". Progress and receipts remain.
3. Repeat with a partial refund on a second order. Expected: order **PartiallyRefunded**, enrolment unchanged.
4. Purchase the same course again. Expected: the revoked row is reactivated and relinked to the new order.

## 7. Record the verification

Create `docs/verification/slice-7/verification-report.md` with:
- Date, CLI version, pinned API version, whether `AllowApiVersionMismatch` was used.
- For each step in sections 5 and 6: the result, the Stripe event IDs (`evt_...`), and the HTTP status returned by `/webhooks/stripe`. Do not record secrets or card data.
- Confirmation that the first run deserialised `checkout.session.*` and `refund.*` (ADR-0009 requires this for the pinned version).

Known gaps to record, not fix in this walkthrough:
- Resolved 2026-11-29: `checkout.session.async_payment_failed` is dispatched and releases the Pending order's coupon hold (`SessionMismatch` flagged on metadata mismatch). Record any test-mode evidence for it in the verification report if you exercise it.
- Missed `checkout.session.completed` events are not re-fetched; they rely on Stripe retries or manual resend (ADR-0009 consequences, runbook `docs/operations/slice-5-recovery-runbook.md` §3).

## 8. Cleanup

- Stop `stripe listen` and the app.
- Remove the test-mode values if you do not want them kept: `dotnet user-secrets remove "Stripe:SecretKey"` and the other `Stripe:` keys.
- Do not delete `EduHub_Dev` rows unless you approve it separately.
