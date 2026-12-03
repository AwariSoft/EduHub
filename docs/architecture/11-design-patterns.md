# 11 — Design Pattern Map

The PDF mandates six patterns. This table says where each lives, how it is built, and why that is the simplest honest implementation. Where a pattern largely duplicates what EF Core already offers, that is stated.

| Pattern | Implementation location | Shape | Justification | Simplification and caveat |
|---|---|---|---|---|
| **N-Tier** | Three projects: `EduHub.Web` → `EduHub.Services` → `EduHub.Data` | One-way references; architecture tests enforce no Web use of Data types | Mandated (NFR-ARCH-01). Clear place for every rule; testable middle layer | Single deployable, not three services (ADR-0002). Compile-time transitivity means a test, not the compiler, enforces the rule |
| **Repository** | Interfaces and implementations in `EduHub.Data/Repositories`; `IRepository<T>` (get, add, remove, find by predicate) plus specific interfaces only where queries need names: `ICourseRepository`, `IEnrollmentRepository`, `IOrderRepository`, `IReportRepository` | Services depend on interfaces; repositories hold all LINQ queries and return entities or projections, never `IQueryable` | Mandated (NFR-ARCH-02). Keeps query logic in one layer and lets Services be unit-tested with fakes | `DbContext` already acts as a repository. The wrapper is thin and does not hide EF features the app needs (`Include`, projections). No repository for tiny lookup tables |
| **Unit of Work** | `EduHub.Data/UnitOfWork`: `IUnitOfWork` exposes the repositories, `SaveChangesAsync`, and `ExecuteInTransactionAsync(Func<Task>)` | One scoped instance per request over the same `AppDbContext`; services own the transaction boundary | Mandated (NFR-ARCH-03). Needed where several changes must commit together: webhook (event + order + enrollments + cart), course decision (status + approval row), review (review + rating aggregate), reorder | Wraps the context's own change tracking and transaction support; no custom change tracker |
| **Strategy** | `EduHub.Services/Commerce/Pricing`: `IPricingStrategy` with `BasePrice`, `InstructorDiscount`, `Promotion`, `Coupon` strategies; `PricingEngine` composes them. Also `Quizzes/Grading`: `IQuestionGrader` per question type | Strategies registered in DI as `IEnumerable`, ordered by an `Order` property | Mandated for pricing and discounts (FR-PAY-04, NFR-ARCH-04). New rule = new class, no edits to the engine | Grading is an optional second use for the same reason; if time is short, grading can be a switch with the pattern kept for pricing |
| **Observer** | `EduHub.Services/Events`: `IEventPublisher` (subject side), `IEventObserver<TEvent>`, observers in the feature folders (`CourseCompletionObserver`, `CertificateIssuanceObserver`, `NotificationObserver`) | In-process, synchronous, post-commit publisher resolves observers from DI, isolates their failures | Mandated for progress tracking and notifications (FR-LRN-08, FR-NOT-01, NFR-ARCH-05). Decouples "lesson completed" from "check completion", "issue certificate", "notify" | Not Rx and not a message broker. In-process means events are not durable; certificate issuance is idempotent and re-checked on read to repair a missed event |
| **Dependency Injection** | Built-in ASP.NET Core container. Composition root: `Program.cs` calls `AddEduHubServices()` (which calls `AddEduHubData()`). Constructor injection everywhere; `ICurrentUser`, `IClock`, `IPaymentGateway`, `IMediaStorage`, `IVideoProcessor`, `ICertificatePdfRenderer` are the seams | Lifetimes: `DbContext`, `UnitOfWork`, repositories, services, observers = scoped; pricing strategies, graders, options, clock = singleton or transient (stateless); hosted workers create a scope per job | Mandated (NFR-ARCH-06). Makes every external dependency replaceable in tests | No third-party container, no service locator. Hosted workers use `IServiceScopeFactory` |

## Patterns deliberately **not** used
- **CQRS and MediatR:** no read/write scale difference to justify them; services plus repositories are enough.
- **Domain-driven aggregates, domain layer project:** rules are procedural in services; a fourth project would violate the three-layer mandate for no gain.
- **AutoMapper:** mappings are few and written by hand, so changes are visible in review.
- **Message broker, Hangfire, Quartz:** the database job table plus hosted workers cover video processing and cleanup.
- **SignalR, Redis, microservices:** not required by the PDF; each has a documented upgrade path where mentioned in these documents.

## Where each pattern is verified

| Pattern | Test |
|---|---|
| N-Tier | architecture test: Web and Services dependency rules |
| Repository | integration tests of repository queries; unit tests use fakes, proving the abstraction is usable |
| Unit of Work | integration test: failure mid-transaction rolls everything back (webhook case) |
| Strategy | unit tests per strategy and for engine ordering; test that every strategy has a unique `Order` |
| Observer | unit tests per observer; test that a failing observer does not fail the publishing service; registration test |
| Dependency Injection | startup test builds the container with validation on (`ValidateOnBuild`, `ValidateScopes`) |
