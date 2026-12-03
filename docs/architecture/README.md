# EduHub Architecture

Status: **Proposed, awaiting approval.** No application code exists. Inputs: `docs/requirements/` (SRS v0.1 and the eight companion documents) and `CLAUDE.md` (graphify rules only; `graphify-out/` does not exist yet).

## Principle
The simplest architecture that satisfies every `[PDF]` requirement: **one ASP.NET Core MVC application, three layers in three projects, one database, one storage account, one background worker in-process.** Every pattern the PDF mandates is used where it earns its place; nothing is added that the PDF or the requirements do not need.

## Documents

| # | Document | Covers |
|---|---|---|
| 01 | [System context, containers, components](01-context-containers-components.md) | brief items 1, 2 |
| 02 | [Solution structure, layers, dependency direction, data model](02-solution-structure-and-layers.md) | 3, 4 |
| 03 | [Authentication and authorization](03-authentication-and-authorization.md) | 5 |
| 04 | [Course management and approval workflow](04-course-management-and-approval.md) | 6 |
| 05 | [Enrollment and payment](05-enrollment-and-payment.md) | 7 |
| 06 | [Video storage, processing, streaming](06-video-architecture.md) | 8 |
| 07 | [Progress tracking and notifications](07-progress-and-notifications.md) | 9 |
| 08 | [Quiz and certificates](08-quiz-and-certificates.md) | 10 |
| 09 | [Errors, logging, validation, caching, reporting](09-cross-cutting.md) | 11 |
| 10 | [Testing and deployment](10-testing-and-deployment.md) | 12 |
| 11 | [Design pattern map](11-design-patterns.md) | pattern locations and justification |
| — | [Architecture decision records](../decisions/README.md) | ADR-0001 to ADR-0014 |

## Architecture at a glance

```mermaid
flowchart LR
    B[Browser<br/>Razor, Bootstrap 5, Video.js, Chart.js] --> W[EduHub.Web]
    W --> S[EduHub.Services<br/>rules, Strategy, Observer, integrations]
    S --> D[EduHub.Data<br/>EF Core, Repository, UnitOfWork, blob storage]
    D --> SQL[(Azure SQL)]
    D --> BL[(Blob Storage)]
    S --> ST[(Stripe)]
    CDN[(CDN)] --> BL
    B -.video.-> CDN
```

## Pattern summary (details in [11](11-design-patterns.md))

| Pattern | Where |
|---|---|
| N-Tier | `EduHub.Web` → `EduHub.Services` → `EduHub.Data` |
| Repository | `EduHub.Data/Repositories` |
| Unit of Work | `EduHub.Data/UnitOfWork` |
| Strategy | `EduHub.Services/Commerce/Pricing` (and `Quizzes/Grading`) |
| Observer | `EduHub.Services/Events` plus observers in feature folders |
| Dependency Injection | composition root `Program.cs` → `AddEduHubServices()` → `AddEduHubData()` |

## Key design calls (full reasons in the ADRs)
1. Direct browser-to-Blob upload with a write-only SAS; a database-backed worker runs FFmpeg (ADR-0007).
2. Video streaming: private containers, authorization endpoint, read-only SAS rounded to 2-hour windows so the CDN can cache (ADR-0008).
3. Stripe Checkout; **only** the signed, idempotent webhook creates enrollments (ADR-0009).
4. Certificate = database row with a snapshot; PDF rendered on demand with iText 7+ (ADR-0010).
5. Observers are in-process and post-commit; the certificate case is self-repairing (ADR-0006).
6. Web never uses Data or Identity types; `IAccountService` wraps Identity (ADR-0004).
7. Single App Service instance, in-memory cache, denormalized rating columns (ADR-0012, ADR-0014).

## Remaining decisions requiring your approval

I proposed an answer for every item. Anything not approved stays as proposed. **AD-01 and AD-02 change the design and should be settled before Week 2.**

| ID | Decision | My proposal | Alternative | Affects |
|---|---|---|---|---|
| AD-01 | App Service OS and how FFmpeg ships | Windows or Linux plan (your choice) on Basic or Standard tier; FFmpeg binaries bundled in the publish package; path in configuration. The free tier is not suitable | Run FFmpeg in a container or a separate service (more infrastructure) | ADR-0007, ADR-0014, 06 §8 |
| AD-02 | Streaming security versus CDN caching | 2-hour time-bucketed SAS shared by authorized viewers, so the CDN caches | Per-user short SAS direct from Blob (stronger, no CDN cache); or verify a CDN SKU with edge token auth | ADR-0008, FR-VID-04, FR-VID-07 |
| AD-03 | Transcoding policy | One 720p H.264/AAC rendition, original deleted after success | Keep original; add more renditions or HLS | ADR-0007 |
| AD-04 | Identity placement | `IAccountService` in Services wraps Identity; Web uses no Data or Identity types | Let Web call `UserManager` and `SignInManager` directly (less code, weaker layering) | ADR-0004 |
| AD-05 | Background work host | In-process hosted workers, one instance | Separate Azure Function or Container Apps job (more infrastructure, scales better) | ADR-0007, ADR-0012 |
| AD-06 | Certificate PDF storage | Render on demand from the snapshot row; store nothing | Generate once and store in Blob | ADR-0010 |
| AD-07 | Project count | Exactly three, entities in `EduHub.Data`, integrations in `EduHub.Services` | Add Domain/Infrastructure projects | ADR-0001 |
| AD-08 | Hosted database, CDN SKU, migration method | Azure SQL (lowest suitable tier); verify the current CDN offering in Azure docs before Week 4; migrations bundle in the pipeline | Other database; startup auto-migrate (not recommended) | ADR-0014, Q-10 |
| AD-09 | Notification delivery | In-app only, 60-second polling | Add email now (needs an SMTP provider) or SignalR | 07, Q-08 |
| AD-10 | Front-end libraries beyond the PDF list | SortableJS for drag-and-drop; libraries vendored into `wwwroot/lib` (LibMan or npm) | Native HTML5 drag-and-drop (more code, worse touch support) | 04 §4 |
| AD-11 | Test tooling | xUnit, NSubstitute, NetArchTest.Rules, `WebApplicationFactory`, LocalDB, Azurite, optional Playwright and k6 | Other mocking library; Testcontainers | ADR-0013 |
| AD-12 | Engagement metrics for FR-ANL-04 | Weekly active learners, lessons completed per week, average watched minutes per active learner | Other metrics you prefer | 07 §4, 09 §5 |

Requirement-level questions from `assumptions-and-questions.md` that also shape the architecture and are still open: **Q-01** completion rule, **Q-02** quiz retakes, **Q-04** commission, **Q-05** refunds, **Q-06** discount stacking, **Q-07** instructor onboarding, **Q-09** Stripe style, **Q-15** edits after publishing, **Q-16** deleting with enrollments, **Q-17** completion threshold, **Q-24** iText licence. The designs above assume the proposed answers and each isolates the rule in one place so a different answer is a small change.

## Known risks (not decisions)
- **FFmpeg:** not shipped by App Service, and not verified on this development machine.
- **CDN SKU:** the current Azure offering for blob video delivery has not been verified; the design only needs a Blob origin, range requests and caching on the full URL.
- **Single instance:** the cache, the worker and the in-process observers all assume it.
- **Progress honesty:** heartbeats record position, so progress can be faked by seeking; accepted for the academic scope.
- **Scope vs four weeks:** the build order in [10 §5](10-testing-and-deployment.md) follows the PDF weeks; the tiers in the SRS are the triage list if time runs short.
