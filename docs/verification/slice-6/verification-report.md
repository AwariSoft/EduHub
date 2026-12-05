# Stripe Slice 6 — Browser and Responsive Verification Report

Date: 2026-11-28
Scope: student cart, checkout status, orders, receipts, refunds (Slice 6 only).
Environment: a scratch database `EduHub_Slice6Verify_*` on `(localdb)\MSSQLLocalDB` with representative seed data. A temporary Kestrel harness ran EduHub.Web on `http://localhost:5187` with a fake payment gateway and fake hosted checkout on `http://localhost:5188`. No live Stripe keys, no real charges, no migration applied in this pass.

**Outcome: conditionally accepted for development.** The browser checklist is complete and the automated checks pass. Seven groups of controls are below the project's 44 px target (section 4). They meet WCAG 2.2 AA SC 2.5.8 (24 px minimum). The user approved deferring them to the consolidated application-wide accessibility audit. The 44 px standard is unchanged, and these exceptions carry forward to that audit. This acceptance does not claim full WCAG 2.2 conformance; target measurements alone do not establish it.

## 1. Evidence (`docs/verification/slice-6/`)

Current evidence is in `screenshots/`:

| File | Content |
|---|---|
| `desktop-1440x900-cart-coupon-applied.png` | Cart with valid coupon |
| `desktop-1440x900-cart-empty.png` | Empty cart |
| `desktop-1440x900-notenrolled.png` | Not-enrolled page with Add to cart |
| `desktop-1440x900-receipt-paid.png` | Paid receipt |
| `desktop-1440x900-receipt-partially-refunded.png` | Partially refunded receipt |
| `desktop-1440x900-receipt-print-view.png` | Print view (sidebar and print button hidden) |
| `tablet-768x1024-cart-empty-auth.png` | Empty cart |
| `tablet-768x1024-notenrolled.png` | Not-enrolled page |
| `tablet-768x1024-public-footer.png` | Public home page footer |
| `mobile-390x844-cart-empty-auth.png` | Empty cart |
| `mobile-390x844-drawer-open-receipt.png` | Workspace drawer open on a receipt |
| `mobile-390x844-login-validation.png` | Login validation message |
| `mobile-390x844-nav-drawer-open.png` | Workspace drawer open |

Also kept: `console-errors-excerpt.txt` and `harness-run-excerpt.txt` (sanitised; scanned for credentials, none found). Earlier captures in the folder root (`desktop-1440x900-cart.png` and similar) are kept for reference.

## 2. Results

### 2a. Receipts and orders

| Check | Result |
|---|---|
| No "-0.00" on a zero discount | Passed (D1 fix, browser) |
| Refund alert shows the refunded amount | Passed at 390, 768, 1440 |
| Status label reads as text, not enum | Passed after fix (D6) |
| Receipt horizontal overflow at 390 | Passed after fix (D8) |
| Long receipt number in top bar at 390 | Failed, then fixed (D13). Sign out now fits; no overflow |
| Print view | Passed (1440) |
| Fresh paid receipt | Passed. Order 7 (25.00 USD) paid through the fake checkout by keyboard only |
| `/orders` console | 0 messages |
| Expired order: receipt and cancel page | Passed |

### 2b. Responsive

| Area | 390 × 844 | 768 × 1024 | 1440 × 900 |
|---|---|---|---|
| Navbar toggler (D9) | Passed | Passed: 44 px, `aria-expanded` and `aria-controls` present | Sidebar shown, no toggler |
| Workspace drawer open and close | Passed | Passed: `aria-expanded` syncs | Sidebar shown |
| Drawer close button (D10) | Passed: 60 × 60 px, closes, focus returns to toggler | Passed: 60 × 60 px, closes, focus returns to toggler | Not applicable |
| Drawer and sidebar links | 44–48 px | 44 px | 44–48 px |
| Empty cart, receipt, NotEnrolled: no overflow | Passed | Passed | Passed |
| Receipt-number links (D11) | Passed at 768 and 1440 (44 px) | Passed (44 px) | Passed (44 px) |
| Public footer, no overflow | Passed | Passed | Passed |

The footer appears only on `_PublicLayout` pages (the default in `Views/_ViewStart.cshtml`). Login and workspace pages do not show it.

### 2c. States

| State | Result |
|---|---|
| Empty cart | Passed (390, 768, 1440) |
| Cart with valid coupon | Passed (1440) |
| Checkout success, paid | Passed. Order 7 reached Paid through the fake hosted checkout and webhook |
| Checkout cancel and expired order | Passed |
| Refunded and partially refunded receipts | Passed (390, 768, 1440) |
| Checkout provider failure | Automated evidence only: integration test `Checkout_provider_failure_keeps_cart_and_shows_error` (`tests/EduHub.Tests.Integration/Commerce/CommerceUiTests.cs`). Not reproduced in the browser |
| Polling timeout on checkout success | Not exercised in browser in this pass |
| Rejected second coupon | Recorded from the earlier pass; the rejection shows in the layout flash (see section 5) |

### 2d. Accessibility and keyboard

| Check | Result |
|---|---|
| Skip link | Passed |
| Focus visibility | Passed |
| Keyboard walkthrough: cart | Passed |
| Keyboard walkthrough: checkout (NotEnrolled → Add to cart → cart → fake checkout → Pay → success, order 7 Paid) | Passed |
| Keyboard walkthrough: orders list → receipt | Passed |
| Login validation messages (D7) | Passed after fix (390). Messages are linked to their fields |
| Console on login | 0 messages |

### 2e. Automated checks (final run, 2026-11-28)

| Command | Exit | Result |
|---|---|---|
| `dotnet build EduHub.slnx -warnaserror` | 0 | 0 warnings, 0 errors |
| `EduHub.Tests.Architecture` | 0 | 2 passed |
| `EduHub.Tests.Unit` | 0 | 102 passed |
| `EduHub.Tests.Integration` | 0 | 194 passed (run after the `eduhub-components.css` change) |
| `dotnet list EduHub.slnx package --vulnerable --include-transitive` | 0 | No vulnerable packages |

Total: **298 tests** (2 + 102 + 194).

## 3. Defects

| ID | Area | Finding | Status |
|---|---|---|---|
| D1 | Cart | "-0.00" on zero discount | Fixed. Browser-verified |
| D2 | Cart and NotEnrolled | Duplicate flash messages; forms wired to the Student area | Fixed. Browser-verified |
| D3 | Sidebar | Transparent background at lg+ overrode ink colour | Fixed in `eduhub-components.css`. Verified at 1440 |
| D4 | Cart coupon | Apply button alignment | Documented, not fixed |
| D5 | Cart after payment | Purchased course and coupon stayed in cart after webhook payment | Fixed in `PaymentSettlementService`. Test: `Paid_session_removes_purchased_course_from_cart_and_clears_applied_coupon` |
| D6 | Receipt badge | Raw enum name shown | Fixed. Test: `Owned_partially_refunded_receipt_shows_readable_status_label` |
| D7 | Login | Validation produced no message text | Fixed in `validation.js`. Verified at 390 |
| D8 | Receipt | 4 px horizontal overflow at 390 | Fixed. Browser re-check passed |
| D9 | Navbar toggler | 33 px tall at 768; no `aria-expanded` | Fixed (CSS and `site.js`). Re-check passed |
| D10 | Drawer close button | 32 × 32 px; did not close (missing `data-bs-target`) | Fixed (60 px, markup). Re-check passed |
| D11 | Receipt-number links | 22 px tall at 390 | Fixed (44 px). Re-check passed |
| D12 | Harness | Lowercase currency from the fake gateway | Fixed in the harness only. Mirrors the real gateway's upper-casing |
| D13 | Workspace top bar | Long receipt number pushed Sign out 3 px past 390 px | Fixed: `.eh-workspace-topbar nav { min-width: 0; }`. Re-check passed (Sign out right edge at 374 px) |

## 4. Deferred exceptions: target sizes (not changed)

Seven groups of controls are below the project's 44 px target. All are at least 24 px, so they meet WCAG 2.2 AA SC 2.5.8. The user approved deferring them to the consolidated application-wide accessibility audit. They are not fixed in Slice 6, and the 44 px standard still applies.

| Element | Measured | Viewports |
|---|---|---|
| "Enrol for free" and "Add to cart" (NotEnrolled) | 33 px tall | 768, 1440 |
| "Print receipt" | 33 px tall | 768, 1440 |
| Cart "Remove" | 29 px tall | Cart |
| Cart "Apply" and "Continue to secure payment" | 33 px tall | Cart |
| Cancel page links | 33 px tall | 1440 |
| Brand "EduHub" link (footer, drawer, sidebar) | 32 px tall | 390, 768, 1440 |
| Login "Remember me" | 24 px tall | 390 |

"Sign out" in the workspace top bar is 49 px at 390 and meets the target.

## 5. Observations

- **Rejected coupon.** Rejection uses the layout flash. The inline branch in `Areas/Student/Views/Cart/Index.cshtml` (bound to `quote.CouponError`) is not reached from the apply flow. Left unchanged.
- **Caching.** App CSS and JS in `_Layout.cshtml`, and `validation.js` in `Login.cshtml`, use `asp-append-version="true"`. Bootstrap and Font Awesome do not. Other layouts were not audited.
- **Sidebar offcanvas.** Adding the base `offcanvas` class hid the desktop sidebar, so it was not used.

## 6. Carried-forward Slice 5 limitations (unchanged)

- Amendment 17 failed-write case: not resolved.
- Alerting: deferred.
- W4-O1 automated refunds: deferred.
- Unexplained `sqlcmd -i` error: unresolved.
- EF 10622 on `CartItem.Course` and `OrderItem.Course`: accepted under Option C.
- `OrderItemRefund` backfill policy: undecided.
- Missed checkout events are not re-fetched from Stripe.

## 7. Test account handling

- The student-b password was reset through ASP.NET Core Identity in the scratch database only, using a temporary tool that refused any database not named `EduHub_Slice6Verify_*`.
- The user typed the new password at a masked prompt. It was not printed, logged or written to a file. The reset tool does not read the harness credentials file.

## 8. Cleanup (completed)

- Harness stopped via `stop.flag`. Ports 5187 and 5188 confirmed closed (no listeners; only TIME_WAIT residue).
- Scratch database `EduHub_Slice6Verify_80a687b92c4845aaa1eb5a9b621c4f0a` dropped. `EduHub_Dev` is still present. No other database was touched.
- Deleted: the temporary `slice6` folder under the user temp directory (harness, state, reset tool, credentials file, logs, baseline files), `.playwright-mcp/`, and `screenshots/tmp-probe.png`.
- `EduHub_Dev` read-only comparison against the baseline (taken before the scratch work): 9 migration rows, including `20261128103819_AddRefundReversalColumns`, and 34 tables. Row counts were 0 for every table except `__EFMigrationsHistory` (9). The current state matches the baseline. This was checked before cleanup. The baseline file was then deleted with the temp folder, so the comparison cannot be re-run from it.

No commits, pushes, dev migrations or Slice 7 work were performed.

## 9. Outcome

Conditionally accepted for development. The browser checklist is complete. Defects D8 to D11 pass re-check, and D13 (top-bar overflow at 390) was found and fixed in this pass. Automated baseline: build with warnings-as-errors (0 warnings, 0 errors); Unit 102 passed; Integration 194 passed; Architecture 2 passed; total 298; transitive dependency audit clean. The fake-gateway paid checkout was verified in the browser (order 7). The seven deferred target-size groups in section 4 carry forward to the consolidated accessibility audit, and this report does not claim full WCAG 2.2 conformance.
