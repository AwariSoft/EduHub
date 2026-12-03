# 02 — Solution Structure, Layers and Dependency Direction

## 1. Solution layout

```
EduHub/
  EduHub.sln
  Directory.Build.props          net10.0, Nullable, ImplicitUsings, TreatWarningsAsErrors
  src/
    EduHub.Web/                  presentation layer          (NFR-ARCH-01)
    EduHub.Services/             business logic layer
    EduHub.Data/                 data access and storage layer
  tests/
    EduHub.UnitTests/            services + architecture rules (no database)
    EduHub.IntegrationTests/     EF Core on LocalDB, WebApplicationFactory, webhook
  docs/
```

Only **three** application projects exist. A fourth "Infrastructure" or "Domain" project was rejected (ADR-0001) because the PDF mandates three layers and the extra project adds references without adding capability.

## 2. Project contents

| Project | Folders | Holds |
|---|---|---|
| `EduHub.Web` | `Controllers`, `Areas/Instructor`, `Areas/Admin`, `ViewModels`, `Views`, `Middleware`, `Filters`, `wwwroot`, `Program.cs` | MVC controllers, Razor views, view models, JS/CSS, middleware, composition root calls. No business rules. |
| `EduHub.Services` | `Accounts`, `Catalog`, `Courses`, `Media`, `Learning`, `Commerce` (`Pricing`, `Orders`), `Quizzes`, `Reviews`, `Certificates`, `Admin`, `Notifications`, `Events`, `Integrations`, `Common` (exceptions, `ICurrentUser`, `IClock`), `DependencyInjection` | Service interfaces and implementations, DTOs, pricing strategies, event observers, integration adapters (Stripe, FFmpeg, iText), hosted workers. |
| `EduHub.Data` | `Entities`, `Configurations`, `Repositories`, `UnitOfWork`, `Storage`, `Migrations`, `Seed`, `AppDbContext.cs`, `DependencyInjection` | EF Core model, Identity user, repository interfaces and implementations, `IUnitOfWork`, blob storage adapter, migrations and seed data. |

### Why these placements
- **Entities live in `EduHub.Data`.** The PDF defines the Data layer as "data access and storage"; EF entities are its model. Services use them directly or map to DTOs at the boundary.
- **Blob storage adapter lives in `EduHub.Data/Storage`** because it is storage. Stripe, FFmpeg and iText are not storage, so they sit in `EduHub.Services/Integrations` behind interfaces defined in Services.
- **Hosted workers live in `EduHub.Services`** and are registered by `Program.cs`.

## 3. Dependency direction

```mermaid
flowchart LR
    Web[EduHub.Web] --> Services[EduHub.Services] --> Data[EduHub.Data]
    UT[UnitTests] --> Services
    UT --> Web
    IT[IntegrationTests] --> Web
```

Rules (verified by tests, see [10](10-testing-and-deployment.md)):

1. `Web` has a project reference to `Services` only. `Services` references `Data`. No upward or sideways reference.
2. `Web` code may not use `EduHub.Data.*` namespaces (repositories, `AppDbContext`, entities). .NET project references are transitive at compile time, so this rule is enforced by an architecture test, not by the compiler (NFR-ARCH-07).
3. `Services` code may not reference `Microsoft.AspNetCore.Mvc` types (no `IActionResult`, no `Controller`). It may use `Microsoft.AspNetCore.Identity` and `IHttpContextAccessor`-free abstractions.
4. Entities are not returned from `Web` controllers to views. Controllers pass service DTOs or view models.
5. Composition: `Program.cs` calls `AddEduHubServices(configuration)`, which itself calls `AddEduHubData(configuration)`. `Web` never names a Data type.

### Identity and the layering rule
`ApplicationUser` is an EF/Identity entity, so it lives in `EduHub.Data`. To keep rule 2, `Web` never touches `UserManager` or `SignInManager`. `Services/Accounts/IAccountService` wraps them (register, sign in, sign out, reset password, role change) and the Web project calls only that interface. Cost: `EduHub.Services` takes a framework reference to ASP.NET Core for `SignInManager` (ADR-0004).

## 4. Layer responsibilities

| Layer | Owns | Must not |
|---|---|---|
| Web | Routing, model binding, `[Authorize]` role gates, DataAnnotations validation, mapping DTO to view model, status codes and redirects, anti-forgery | Contain pricing, workflow or ownership rules; touch the database |
| Services | All business rules (BR-*), course workflow, pricing, progress, quiz scoring, certificate issuance, resource-ownership checks, transaction boundaries (via `IUnitOfWork`), event publishing, external service calls | Know about HTTP, views or SQL |
| Data | EF mapping, queries, repositories, `IUnitOfWork`, migrations, seed, blob storage SDK use | Contain business decisions; expose `IQueryable` to callers |

## 5. Data model overview (core entities)

```mermaid
erDiagram
    ApplicationUser ||--o| StudentProfile : has
    ApplicationUser ||--o| InstructorProfile : has
    Category ||--o{ Category : "parent of"
    Category ||--o{ Course : classifies
    InstructorProfile ||--o{ Course : owns
    Course ||--o{ Section : contains
    Section ||--o{ Lesson : contains
    Lesson ||--o| VideoAsset : "has video"
    Course ||--o{ Quiz : has
    Quiz ||--o{ Question : contains
    Question ||--o{ AnswerOption : offers
    StudentProfile ||--o{ Enrollment : makes
    Course ||--o{ Enrollment : receives
    Enrollment ||--o{ LessonProgress : tracks
    Lesson ||--o{ LessonProgress : "progress of"
    Order ||--o{ OrderItem : lists
    Course ||--o{ OrderItem : "sold as"
    Course ||--o{ Review : "rated by"
    Review ||--o{ ReviewHelpfulVote : receives
    Enrollment ||--o| Certificate : earns
    Course ||--o{ ApprovalDecision : "reviewed in"
```

Full entity list (names reconstructed from the PDF plus those required by features; see SRS §7): the diagram above plus `Tag`, `CourseTag`, `Note`, `Bookmark`, `QaQuestion`, `QaAnswer`, `Announcement`, `Cart`, `CartItem`, `Coupon`, `Promotion`, `StripeEvent`, `QuizAttempt`, `AttemptAnswer`, `Notification`, `PlatformSetting`.

Conventions: integer identity keys; UTC `DateTime` columns through `IClock`; `RowVersion` on `Course`, `Order`, `Coupon` for optimistic concurrency; soft delete flag on `Course` (BR-22); unique indexes on `Enrollment(StudentId, CourseId)`, `Certificate.Code`, `StripeEvent.EventId`, `Coupon.Code`, `Review(StudentId, CourseId)`, `ReviewHelpfulVote(ReviewId, UserId)`.

`Course` carries denormalized `AverageRating` and `ReviewCount`, updated in the same transaction as the review change, so listing pages need no aggregate query (ADR-0012).
