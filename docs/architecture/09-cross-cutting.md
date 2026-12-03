# 09 — Error Handling, Logging, Validation, Caching and Reporting

Requirements: NFR-AVL-03, NFR-SEC-05, NFR-PERF-01, FR-ADM-05/06, FR-ANL-*. ADR-0011, ADR-0012.

## 1. Validation (three layers, each with a different job)

| Layer | What | How |
|---|---|---|
| Web | Shape of input: required, length, range, format | DataAnnotations on view models and API request models; `ModelState` check; client-side validation from the same attributes |
| Services | Business rules: BR-04 submit checks, coupon validity, enrollment ownership, state transitions, passing score | Explicit checks that throw `BusinessRuleException` with a user-safe message |
| Data | Integrity: unique indexes, foreign keys, `RowVersion` | Database constraints. A constraint violation is a bug or a race, not a user message, except the known ones (duplicate enrollment, duplicate review) which services pre-check and also catch |

No validation library is added (FluentValidation rejected: the rules are few and the attributes already cover input shape).

## 2. Error handling

Services signal failure with a small exception set in `EduHub.Services/Common`:

| Exception | Meaning | HTTP |
|---|---|---|
| `NotFoundException` | resource missing or not visible to the caller | 404 |
| `ForbiddenException` | role is right, action not allowed | 403 |
| `BusinessRuleException` | rule violated, message safe to show | 400 / form error |
| `ConflictException` | concurrency or duplicate | 409 |
| anything else | bug or outage | 500 |

`ExceptionHandlingMiddleware` (Web) maps them:
- Browser requests: friendly error page (404, 403, generic 500), never a stack trace outside Development. For `BusinessRuleException` in form posts, controllers catch it and add it to `ModelState`.
- API requests (`/api/*`, `Accept: application/json`): RFC 7807 `ProblemDetails`, with a `traceId`.
- The Stripe webhook returns 400 for a bad signature and 500 for transient failures so Stripe retries; it returns 200 for a duplicate event.

Expected outcomes (login failed, coupon invalid) are returned as result values, not thrown, so ordinary user mistakes do not flow through exception handling.

## 3. Logging and monitoring

- `ILogger<T>` with structured templates; **Application Insights** as the sink in Azure (`Microsoft.ApplicationInsights.AspNetCore`), console in development. No third logging framework.
- Every request carries a trace id (the ASP.NET `Activity`), included in logs and in error pages and `ProblemDetails`, so a user can quote it.
- Log levels: Information for state changes (order paid, course approved, certificate issued, video ready); Warning for rejected input patterns, failed observers and retries; Error for unhandled exceptions and failed video jobs.
- Never logged: passwords, tokens, Stripe secrets, full card or webhook bodies, SAS URLs (log the blob name instead).
- Audit trail: `ApprovalDecision`, `StripeEvent` and `Order` already record who/when for the sensitive actions (FR-ADM-08); no separate audit framework.
- Health: `/health` endpoint (database and blob reachability) used by Azure's health check.

## 4. Caching

| Data | Strategy | Invalidation |
|---|---|---|
| Category and subcategory tree | `IMemoryCache`, 10 min absolute | evicted on any category change |
| Platform settings | `IMemoryCache`, 1 min | evicted on save |
| Course average rating and review count | **denormalized columns on `Course`**, updated in the review transaction | none needed |
| Catalog first page, featured | `IMemoryCache`, 60 s, keyed by filter | time based |
| Static assets | response caching headers + fingerprinted file names; images and video via CDN | file name change |

`IMemoryCache` is per instance. This design assumes **one App Service instance**. Scaling out needs a shared cache (Azure Cache for Redis) behind the same `ICacheService` seam (`shortcut:` upgrade when a second instance is added) (FR-DEP-05, NFR-PERF-01).

## 5. Reporting and analytics (Chart.js)

- `IReportRepository` returns **projections** (`Select` into DTOs), not entities, for: best-selling courses, completion rate per course, instructor earnings, engagement metrics, revenue trend (FR-ANL-01..05).
- Aggregation is done by SQL (`GROUP BY` via EF Core LINQ), parameterized by date range; no raw SQL and no reporting database. Indexes: `Order(PaidAt)`, `OrderItem(CourseId)`, `Enrollment(CourseId, CompletedAt)`, `LessonProgress(UpdatedAt)`.
- Controllers return JSON for Chart.js through `Api` actions; the page loads the chart configuration and fetches data. Instructor endpoints filter by owner; Admin sees all (role matrix).
- Money values are computed from the `OrderItem` snapshots (ADR in [05](05-enrollment-and-payment.md)), so sales reports and earnings charts agree.

## 6. Time, identity and configuration

- All times are UTC through `IClock` (replaceable in tests). Display converts in the browser.
- Configuration is strongly typed options (`StripeOptions`, `MediaOptions`, `StorageOptions`, `SeedOptions`) bound from `appsettings`, user-secrets and App Service settings, validated at startup so a missing secret fails fast.
- Database migration is applied by the deployment pipeline (see [10](10-testing-and-deployment.md)); development may auto-migrate.
