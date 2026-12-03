# 10 — Testing and Deployment Strategy

Requirements: NFR-MAINT-01/02, NFR-DEPLOY-*, FR-DEP-01..06, NFR-DOC-04. ADR-0013, ADR-0014.

## 1. Testing strategy

Two test projects, deliberately few.

| Level | Project | Scope | Tools | Database |
|---|---|---|---|---|
| Unit | `EduHub.UnitTests` | `Services` logic against fakes: pricing chain, coupon rules, workflow transitions and BR-04, progress and completion rules, quiz graders and scoring, certificate code generator, observers, authorization/ownership checks | xUnit, NSubstitute (or hand-written fakes for repositories) | none |
| Architecture | `EduHub.UnitTests` | dependency rules: Web has no `EduHub.Data` usage; Services has no MVC types; every `IEventObserver<T>` is registered; every `IPricingStrategy` has a unique `Order` | NetArchTest.Rules | none |
| Integration | `EduHub.IntegrationTests` | EF mappings and unique indexes, repository queries, `UnitOfWork` transaction rollback, Stripe webhook idempotency, checkout to enrollment flow, secure-video authorization, role gates via `WebApplicationFactory` | xUnit, `WebApplicationFactory`, EF Core on **LocalDB** (present on this machine), Azurite for blob | LocalDB, one database per test run, reset between tests |
| End to end (optional) | outside the solution | smoke path: browse, register, enroll free, watch, complete, certificate, verify | Playwright (available in this environment) | seeded test database |
| Performance | scripts in `/tests/perf` | catalog and course page under load, signed-URL endpoint, checkout creation (FR-DEP-04) | k6 (to install) or Azure Load Testing | production-like data volume |

Principles:
- **Test the rule where it lives.** Pricing, workflow and completion logic are unit tests; no controller test re-checks them.
- **External services are behind interfaces** (`IPaymentGateway`, `IMediaStorage`, `IVideoProcessor`, `ICertificatePdfRenderer`, `IClock`), so unit tests use fakes. Stripe webhook tests use real signed payload fixtures generated with the test endpoint secret.
- The acceptance criteria in `docs/requirements/acceptance-criteria.md` are the test backlog; each `AC-FR-*` maps to at least one test name containing its id.
- Coverage is not a gate on percentage; the gate is that every business rule (BR-*) with a computation has a unit test (NFR-MAINT-02).

## 2. Environments

| Environment | Database | Storage | Stripe | Notes |
|---|---|---|---|---|
| Local | SQL Server Express / LocalDB | Azurite | test mode, Stripe CLI forwards webhooks | user-secrets; `ffmpeg` must be installed (not yet verified on this machine) |
| CI | LocalDB or SQL container | Azurite container | fixtures only | no secrets needed |
| Azure (single environment for the academic delivery) | Azure SQL Database (lowest suitable tier) | Storage account + CDN | test mode | App Service application settings |

A separate staging slot is **not** planned (cost and scope); a deployment slot can be added later with no design change.

## 3. Azure deployment

```mermaid
flowchart LR
    Dev[Push to main] --> CI[GitHub Actions<br/>restore, build, test]
    CI --> Pub[dotnet publish<br/>+ ffmpeg binaries]
    CI --> Bundle[EF migrations bundle]
    Bundle -->|apply| SQL[(Azure SQL)]
    Pub -->|deploy| App[App Service]
    App --> SQL
    App --> Blob[(Storage account)]
    CDN[(CDN)] --> Blob
    App --> AI[(Application Insights)]
```

| Resource | Choice | Why |
|---|---|---|
| App Service plan | Basic or Standard tier, single instance, OS decided in AD-01 | FFmpeg needs CPU and disk; free tier is not suitable; one instance matches the in-memory cache |
| Azure SQL Database | smallest tier that passes the load test | cost |
| Storage account | one account, three containers (06), CORS configured | simple |
| CDN | SKU verified from current Azure docs, origin = storage account | FR-VID-07 |
| Identity to Azure | App Service **managed identity** for Blob (user delegation SAS) and SQL where supported; otherwise connection strings in app settings | no keys in code (NFR-SEC-06) |
| Application Insights | one resource | NFR-AVL-03 |

**Pipeline steps:** restore, build with warnings as errors, run unit tests, run integration tests (CI service containers), publish, generate an EF Core **migrations bundle** (`dotnet ef migrations bundle`), run the bundle against Azure SQL, deploy the package, call `/health`. Rollback: redeploy the previous package; migrations are written additive-first (expand, then contract in a later release) so a code rollback stays compatible.

**Operations:** `/health` for Azure health check, alerts on 5xx rate and failed `VideoAsset` count, a runbook in the deployment document (NFR-DOC-04). Stripe webhook endpoint registered for the production URL; the endpoint secret goes in app settings.

## 4. Documentation deliverables (NFR-DOC-01..04)
Architecture (this folder), setup guide (local prerequisites: .NET 10 SDK, SQL Server Express or LocalDB, Node, Azurite, FFmpeg, Stripe CLI), user guides per role, Azure deployment guide. Written in Week 4, drafted as each week finishes.

## 5. Suggested delivery order inside the four weeks (aligned to the PDF weeks, no scope removed)

| Week | Architecture work |
|---|---|
| W1 | Solution skeleton, DI composition, `AppDbContext` + Identity + migrations, generic repository + `UnitOfWork`, seed (admin, categories, sample courses), catalog queries, architecture tests |
| W2 | Course workflow, builder, direct-to-Blob upload, `VideoProcessingWorker`, streaming endpoint, Q&A, announcements |
| W3 | Progress + observers, notes, bookmarks, cart, pricing strategies, Stripe Checkout + webhook, quizzes, reviews |
| W4 | Certificates, admin, analytics, caching, performance test, Azure deployment, documentation |
