# Phase 1 — Week 1: Foundation, Auth, Data, Catalog

Index: [MASTER_PLAN.md](MASTER_PLAN.md). Every task also satisfies the global DoD (MASTER_PLAN §4). Test ids use `AC-<FR-ID>` from `docs/requirements/acceptance-criteria.md`. Detail sources: `docs/architecture/*`, `docs/database/*`, `docs/design/*`.

**Week goal:** a visitor can browse seeded courses, register, log in, apply as instructor; schema M01–M04 exists.

### W1-01 — Solution skeleton, DI composition, health endpoint
- **Reqs:** NFR-ARCH-01/06. **Deps:** P0-01 (AD-07, AD-11 approved). **Risk:** L. **Skills:** eduhub-backend, eduhub-testing. **Migration:** none.
- **Files:** `EduHub.sln`; `src/EduHub.Web`, `src/EduHub.Services`, `src/EduHub.Data` (class libs + MVC); `tests/EduHub.Tests.Unit`, `.Integration`, `.Architecture`; `Directory.Build.props` (nullable, warnings as errors, net10.0); `.editorconfig`; `.gitignore`; `Program.cs`; `ServiceCollectionExtensions` (`AddEduHubServices`, `AddEduHubData`); `HealthController`.
- **Steps:** create projects with references Web→Services→Data; add test packages (xUnit, NSubstitute, NetArchTest.Rules, Mvc.Testing); composition root only in Web; `/health` returns 200 JSON.
- **Acceptance:** solution builds clean; `GET /health` 200; no Data reference from Web.
- **Tests:** integration `Health_ReturnsOk` via WebApplicationFactory.
- **DoD:** README run instructions; test projects discovered by `dotnet test`.

### W1-02 — Architecture tests
- **Reqs:** NFR-ARCH-07. **Deps:** W1-01. **Risk:** L. **Skills:** eduhub-testing. **Migration:** none.
- **Files:** `tests/EduHub.Tests.Architecture/LayerDependencyTests.cs`.
- **Steps:** NetArchTest rules: Data !→ Services/Web; Services !→ Web; Web !→ Data and Microsoft.AspNetCore.Identity types; controllers do not reference repositories.
- **Acceptance:** rules fail when a forbidden reference is introduced (verify once by temporary violation).
- **Tests:** the rule tests themselves.
- **DoD:** run in `dotnet test` default set.

### W1-03 — Cross-cutting: IClock, ICurrentUser, exceptions, errors, logging
- **Reqs:** ADR-0011, NFR-MAINT, NFR-SEC (no stack traces). **Deps:** W1-01. **Risk:** L. **Skills:** eduhub-backend, eduhub-security. **Migration:** none.
- **Files:** Services: `Abstractions/IClock`, `SystemClock`, `ICurrentUser`, `Exceptions/{NotFound,Forbidden,Validation,Conflict}Exception`; Web: `HttpContextCurrentUser`, `Middleware/ExceptionHandling`, `Views/Shared/Error*.cshtml`, `StatusCodePages`; Serilog or built-in ILogger config with request correlation id.
- **Steps:** map exceptions to 404/403/400/409 pages; log unexpected with correlation id, never show details; fake clock for tests.
- **Acceptance:** unknown route shows branded 404; thrown `ForbiddenException` gives 403 page; no stack trace in non-Development.
- **Tests:** integration for 404/403/500 pages; unit for exception mapping.
- **DoD:** logs contain no PII/secrets (checked).

### W1-04 — Frontend foundation
- **Reqs:** NFR-USAB-01/02, Q-14. **Deps:** W1-01. **Risk:** M. **Skills:** eduhub-frontend, frontend-ui-engineering, figma (targeted node only when a token is needed). **Migration:** none.
- **Files:** `wwwroot/css/{eduhub-variables,site,components}.css`; `wwwroot/js/{site,ui}.js`; `wwwroot/lib` via libman (Bootstrap 5, Font Awesome 6, Video.js, Chart.js, Progress.js, SortableJS); layouts `_Layout`, `_PublicLayout`, `_AuthLayout`, `_WorkspaceLayout`; partials: navbar, footer, alerts/toasts, pagination, empty-state, loading, course-card, form-field; `_ValidationScriptsPartial`.
- **Steps:** tokens from `design-tokens.md` (primary #5B50E8, Inter, radius 8px); skip-link, landmarks, focus styles; a style-guide page under Development only.
- **Acceptance:** layouts render at 390/768/1440; keyboard-reachable nav; contrast of tokens ≥ AA.
- **Tests:** Playwright smoke screenshot of style guide (outside .sln) or manual checklist if Playwright not yet set up.
- **DoD:** no inline CSS/JS; libs vendored, no CDN runtime dependency.

### W1-05 — Data foundation: AppDbContext, Identity, Repository, UoW
- **Reqs:** FR-AUTH-02, NFR-ARCH-02/03. **Deps:** W1-03. **Risk:** M. **Skills:** eduhub-database, eduhub-backend. **Migration:** **M01 Identity**.
- **Files:** Data: `AppDbContext`, `Entities/ApplicationUser`, `Repositories/{IRepository<T>,Repository<T>,IUnitOfWork,UnitOfWork}` (ADR-0003: interfaces in Data), `Configurations/`; roles Student/Instructor/Admin seeded by `RoleSeeder` at startup (idempotent); connection string from user-secrets; `UtcDateTime` conventions.
- **Steps:** Identity tables on `ApplicationUser` (DisplayName, CreatedUtc); generic repo (Get, Query, Add, Remove); UoW `SaveChangesAsync(ct)`; review generated SQL.
- **Acceptance:** `dotnet ef database update` creates schema on LocalDB; roles present after startup; second startup creates no duplicates.
- **Tests:** integration (LocalDB) `RoleSeeder_IsIdempotent`, UoW commit/rollback.
- **DoD:** migration header lists FR ids; `MigrateOnStartup` only in Development.

### W1-06 — Catalog and profile entities
- **Reqs:** FR-COURSE-02/09, FR-CAT-05, FR-AUTH-05/06, Q-11, Q-13. **Deps:** W1-05. **Risk:** M. **Skills:** eduhub-database. **Migration:** **M02 CatalogProfiles**.
- **Files:** entities Category (self-parent), Tag, CourseTag, InstructorProfile (ApprovalStatus), StudentProfile (+ preferences), Course (Slug, Price decimal(18,2), DiscountPrice, Status enum, IsDeleted, RowVersion, AverageRating, ReviewCount, ThumbnailPath, InstructorId), Section, Lesson (Order, IsFreePreview, DurationSeconds); Fluent configurations; global query filter `!IsDeleted` on Course.
- **Steps:** explicit keys, FKs with `Restrict`/`Cascade` stated per relationship; unique Slug; indexes on (Status, CategoryId), InstructorId.
- **Acceptance:** model builds; migration SQL reviewed; decimal precision set; no cascade cycles.
- **Tests:** integration persistence tests per aggregate; soft-delete filter test.
- **DoD:** ER summary appended to `docs/database` if it differs.

### W1-07 — Learning-core entities
- **Reqs:** FR-ENR-02, FR-LRN-03, FR-REV (schema). **Deps:** W1-06. **Risk:** M. **Skills:** eduhub-database. **Migration:** **M03 LearningCore**.
- **Files:** Enrollment (EnrolledUtc, CompletedUtc, unique Student+Course), LessonProgress (WatchedSeconds, LastPositionSeconds, IsCompleted, unique Enrollment+Lesson), Review (Rating 1–5 check, Comment, unique Student+Course).
- **Acceptance:** duplicate enrollment and duplicate review rejected by DB.
- **Tests:** integration unique-index tests (`DuplicateEnrollment_Throws`).
- **DoD:** as W1-06.

### W1-08 — Seed: categories, sample courses, admin seeder
- **Reqs:** FR-CAT-09, FR-AUTH-08, PD-06. **Deps:** W1-07. **Risk:** M. **Skills:** eduhub-database, eduhub-security. **Migration:** **M04 SeedCatalog** (HasData).
- **Files:** `Data/Seed/*`, `AdminSeeder` (reads `Seed:AdminEmail`/`Seed:AdminPassword` from user-secrets; skips with a warning if absent; never runs in Production without config).
- **Steps:** 6–8 categories; 5–10 published sample courses with sections, lessons, placeholder thumbnails; fictional instructor data only; instructor account for sample courses created by seeder with a non-login state (no password).
- **Acceptance:** fresh DB shows seeded catalog; admin can log in after seeder with secrets set; no credentials in repo.
- **Tests:** integration `AdminSeeder_CreatesOnce`, `SeedData_HasPublishedCourses`.
- **DoD:** grep of repo finds no passwords.

### W1-09 — Account service and auth UI
- **Reqs:** FR-AUTH-01..04. **Deps:** W1-04, W1-08 (AD-04). **Risk:** M. **Skills:** eduhub-backend, eduhub-security, eduhub-frontend. **Migration:** none.
- **Files:** Services `IAccountService/AccountService` (wraps UserManager/SignInManager; DTOs only), `IEmailSender` + `FileEmailSender`; Web `AccountController`, view models, views Register/Login/ForgotPassword/ResetPassword; lockout, cookie settings (HttpOnly, SameSite=Lax, Secure), antiforgery.
- **Steps:** register as Student; generic login error text; return-url open-redirect guard (`Url.IsLocalUrl`); password policy per settings.
- **Acceptance:** register/login/logout/reset work with dev email sink; lockout after repeated failures; no user enumeration on reset.
- **Tests:** unit service tests; integration flows; open-redirect test; `AC-FR-AUTH-*`.
- **DoD:** architecture test still green.

### W1-10 — Instructor application, roles, profiles
- **Reqs:** FR-AUTH-05/06/07, Q-07, BR-29. **Deps:** W1-09. **Risk:** M. **Skills:** eduhub-backend, eduhub-security. **Migration:** none (M02 already has the columns).
- **Files:** `IProfileService`, `InstructorApplication` DTOs, `ProfileController`, views (edit profile, apply to teach, application status); `[Authorize(Roles)]` policies `InstructorOnly`, `AdminOnly`, `ApprovedInstructor`.
- **Steps:** a student applies → ApprovalStatus Pending; admin decision UI is deferred to W4-04 so, for W1–W3, approval is a documented admin service method plus a minimal admin action in W2-13 (until then via test seed); role switch only on approval; one role per user.
- **Acceptance:** Student cannot reach instructor area; pending instructor cannot publish; profile edits only own record (IDOR test).
- **Tests:** policy integration tests; IDOR test; unit state tests.
- **DoD:** limitation documented: approval UI arrives in W2-13/W4-04.

### W1-11 — Catalog browse, search, filter, category nav, course detail
- **Reqs:** FR-CAT-01..04/06..08. **Deps:** W1-08, W1-04. **Risk:** M. **Skills:** eduhub-backend, eduhub-frontend. **Migration:** none.
- **Files:** `ICatalogService` (query DTOs, paging, filter: category, tag, price, rating, level; sort); `CatalogController`, `CourseController.Details`; views with cards, filters, pagination, empty/loading states; search with parameterised LIKE.
- **Steps:** only Published, non-deleted courses; page size cap; projections (no entities); detail shows curriculum, free-preview marker, instructor, rating.
- **Acceptance:** seeded courses listed; filters and paging work; unpublished course gives 404; responsive at three widths.
- **Tests:** service unit tests (filters, paging, cap); integration for 404 on Draft; XSS test on search term echo.
- **DoD:** Playwright or manual responsive check recorded.

## Phase gate
- [ ] Tasks W1-01…W1-11 done and committed · [ ] M01–M04 applied locally · [ ] architecture tests green · [ ] browse→register→login demo works · [ ] PROJECT_STATUS updated.
