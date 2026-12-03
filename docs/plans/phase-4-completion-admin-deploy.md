# Phase 4 — Week 4: Certificates, Admin, Analytics, Hardening, Deployment, Docs

Index: [MASTER_PLAN.md](MASTER_PLAN.md). Global DoD applies. Fields: Reqs · Deps · Risk · Skills · Migration · Files · Steps · Acceptance · Tests · DoD.

**Week goal:** certificates, full admin area and analytics, performance/security pass, deployed to Azure, documentation complete.

### W4-01 — Completion rule and certificate issuance
- **Reqs:** FR-CERT-02/03/06, BR-13/18/19. **Deps:** W3-01, W3-11. **Risk:** H. **Skills:** eduhub-backend, eduhub-database. **Migration:** **M17 Certificates** (Certificate: unique EnrollmentId, unique Code, snapshot of student name, course title, instructor name, issued UTC).
- **Files:** `ICertificateService`; handler on `LessonCompleted`/quiz passed: when all lessons complete (and required quizzes passed) set `CompletedUtc` and issue exactly one certificate; Code = cryptographically random, non-guessable.
- **Acceptance:** exactly one certificate per enrollment under concurrency; renaming student/course later does not change snapshot.
- **Tests:** unit rule; concurrency test on unique index; snapshot test.
- **DoD:** none extra.

### W4-02 — Certificate PDF (iText 7+) and download
- **Reqs:** FR-CERT-01/07, AD-06, Q-24. **Deps:** W4-01. **Risk:** M. **Skills:** eduhub-backend. **Migration:** none.
- **Files:** `ICertificatePdfRenderer` (iText 7+); download action for owner only; AGPL note recorded in docs.
- **Acceptance:** valid PDF with code and verification URL; other users 403.
- **Tests:** renderer returns PDF header bytes and contains code text; access test.
- **DoD:** license decision recorded.

### W4-03 — Public verification page and LinkedIn share
- **Reqs:** FR-CERT-04/05, Q-18. **Deps:** W4-01. **Risk:** L. **Skills:** eduhub-frontend, eduhub-security. **Migration:** none.
- **Files:** anonymous `/verify/{code}` showing snapshot fields only; LinkedIn Add-to-Profile URL and share link.
- **Acceptance:** unknown code → neutral not-found; no personal data beyond snapshot; rate limiting on endpoint.
- **Tests:** integration; enumeration/rate-limit test.
- **DoD:** LinkedIn part is Tier 3.

### W4-04 — Admin user management
- **Reqs:** FR-ADM-01, BR-26. **Deps:** W3-16. **Risk:** M. **Skills:** eduhub-backend, eduhub-security. **Migration:** none.
- **Files:** `IUserAdminService` (search, view, deactivate/reactivate, role change within BR-29, instructor application decisions); admin cannot deactivate self or last admin.
- **Acceptance:** deactivated user cannot sign in (security stamp refreshed); last-admin protection.
- **Tests:** unit guard rules; integration role tests.
- **DoD:** audit log entry via logging.

### W4-05 — Admin categories and tags
- **Reqs:** FR-ADM-03/04, FR-CAT-05. **Deps:** W3-16. **Risk:** L. **Skills:** eduhub-backend, eduhub-frontend. **Migration:** none.
- **Files:** CRUD with unique slug; delete blocked when in use; cycle prevention in category parents.
- **Acceptance:** cannot delete in-use category; parent cycle rejected.
- **Tests:** unit cycle detection; integration.
- **DoD:** none extra.

### W4-06 — Admin platform settings UI
- **Reqs:** FR-ADM-07. **Deps:** W2-03, W3-16. **Risk:** L. **Skills:** eduhub-frontend. **Migration:** none.
- **Files:** settings form over `IPlatformSettingsService`; changes apply only to future orders (snapshots protect history).
- **Acceptance:** validation ranges; admin only.
- **Tests:** integration.
- **DoD:** none extra.

### W4-07 — Sales and revenue analytics
- **Reqs:** FR-ADM-05/06, FR-ANL-01/03/05/06. **Deps:** W3-15, W3-16. **Risk:** M. **Skills:** eduhub-backend, eduhub-frontend, dataviz. **Migration:** none.
- **Files:** `IAnalyticsService` (sales over time, revenue, best-selling courses, top instructors) as DB-side aggregates; Chart.js views with data table fallback; date-range filter.
- **Acceptance:** totals reconcile with orders; only Paid orders count; empty range handled.
- **Tests:** unit/integration aggregates against known fixture.
- **DoD:** charts accessible (summary text, table).

### W4-08 — Completion and engagement analytics (Tier 3)
- **Reqs:** FR-ANL-02/04, AD-12. **Deps:** W4-07. **Risk:** M. **Skills:** eduhub-backend, dataviz. **Migration:** none.
- **Files:** completion rate per course; engagement = weekly active learners, lessons completed/week, avg watched minutes per active learner.
- **Acceptance:** definitions shown on page; matches fixture.
- **Tests:** aggregate tests.
- **DoD:** cut if behind.

### W4-09 — Admin dashboard
- **Reqs:** FR-ADM-10, FR-ANL-07. **Deps:** W4-04…W4-08. **Risk:** M. **Skills:** eduhub-frontend. **Migration:** none.
- **Files:** KPI tiles, pending approvals, recent activity, links to admin pages.
- **Acceptance:** all tiles use services; responsive.
- **Tests:** integration; Playwright smoke.
- **DoD:** none extra.

### W4-10 — Caching
- **Reqs:** FR-DEP-05, NFR-PERF-01, ADR-0012. **Deps:** W4-09. **Risk:** M. **Skills:** eduhub-backend. **Migration:** none.
- **Files:** `IMemoryCache` for categories, home/catalog first page, analytics aggregates; explicit invalidation on writes; short TTLs.
- **Acceptance:** never caches user-specific or authorization data; invalidation tested.
- **Tests:** unit cache hit/invalidate.
- **DoD:** single-instance limitation documented.

### W4-11 — Performance testing and optimization
- **Reqs:** FR-DEP-04, NFR-PERF-03. **Deps:** W4-10. **Risk:** M. **Skills:** performance-optimization. **Migration:** **M18 PerfIndexes** only if measurements justify.
- **Files:** `tests/perf/*.js` (k6, outside .sln); results note in docs.
- **Steps:** baseline catalog, search, learn pages; inspect query plans; add indexes or fix N+1 only where measured.
- **Acceptance:** targets from NFR-PERF met or gap documented.
- **Tests:** k6 scripts run locally.
- **DoD:** before/after numbers recorded.

### W4-12 — Security, accessibility and E2E hardening
- **Reqs:** NFR-SEC, NFR-USAB-02. **Deps:** W4-11. **Risk:** M. **Skills:** eduhub-security, accessibility-engineering, eduhub-testing. **Migration:** none.
- **Files:** security headers (CSP, X-Content-Type-Options, frame options), rate limits on auth, Playwright E2E suite (critical journeys), axe-core scans.
- **Steps:** walk the OWASP checklist against every controller (authz, IDOR, CSRF, XSS, upload, redirect); fix findings.
- **Acceptance:** no critical axe violations on key pages; all state-changing POSTs have antiforgery; role matrix test passes for every route.
- **Tests:** route-authorization reflection test; Playwright journeys.
- **DoD:** findings log with resolutions.

### W4-13 — CI/CD and deployment assets (authored locally)
- **Reqs:** FR-DEP-06, NFR-DEPLOY-03, AD-01/08, Q-10. **Deps:** W4-12. **Risk:** M. **Skills:** eduhub-deployment, ci-cd-and-automation. **Migration:** none.
- **Files:** GitHub Actions workflow (build, test, migrations bundle, deploy job gated), `appsettings.Production.json` (no secrets), infra notes/Bicep or CLI script, ffmpeg packaging notes; verify current CDN SKU in Azure docs.
- **Acceptance:** workflow lints; dry run locally where possible; no cloud calls.
- **Tests:** CI run on a branch (free tier) only if owner approves.
- **DoD:** secrets listed by name only.

### W4-14 — Azure deployment (paid — owner approval required)
- **Reqs:** FR-DEP-01/02/03, FR-VID-07. **Deps:** W4-13. **Risk:** H. **Skills:** eduhub-deployment. **Migration:** run efbundle.
- **Steps:** owner approves cost; create resource group, App Service, Azure SQL (lowest tier), Storage, CDN, App Insights, Key Vault/app settings; apply bundle; deploy; smoke test; Stripe test webhook endpoint.
- **Acceptance:** public URL serves app; upload→process→stream works on Azure; no secrets in repo.
- **Tests:** smoke checklist; Playwright against deployed URL.
- **DoD:** teardown notes/cost recorded.

### W4-15 — Documentation set
- **Reqs:** NFR-DOC-01..04. **Deps:** W4-14. **Risk:** L. **Skills:** documentation-and-adrs. **Migration:** none.
- **Files:** README, setup guide, architecture overview, ADRs set to Accepted/Superseded, user guide, API/route list, testing guide, known limitations, final PROJECT_STATUS.
- **Acceptance:** fresh-clone setup reproduced from README.
- **Tests:** follow README on clean checkout.
- **DoD:** limitations explicitly listed.

### Optional (cut first)
- **W4-O1 Refund (FR-PAY-10, M19 if needed):** admin refund via Stripe test mode; revokes enrollment per Q-05; idempotent.
- **W4-O2 Admin removes reviews (FR-REV-07):** soft remove with reason; aggregates recalculated.
- **W4-O3 Certificate revocation (FR-CERT-08):** flag on certificate; verification page shows revoked.
- Each: Risk M/L; tests = service unit + role integration; deps per MASTER_PLAN.

## Phase gate
- [ ] W4-01…W4-15 done (optional items as time allows) · [ ] M17 (and M18/M19 if used) applied · [ ] security + a11y findings closed · [ ] deployed and smoke-tested · [ ] docs complete.
