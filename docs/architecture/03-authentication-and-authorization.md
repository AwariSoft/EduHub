# 03 — Authentication and Authorization

Requirements: FR-AUTH-01..08, NFR-SEC-03..07, role-permission-matrix. ADR-0004.

## 1. Authentication

- **ASP.NET Core Identity** with `ApplicationUser : IdentityUser<int>`, stored by EF Core in the application database (NFR-TECH-03).
- **Cookie authentication** (server-rendered MVC). Cookie: `HttpOnly`, `Secure`, `SameSite=Lax`, sliding expiration 14 days, 8 hours without "remember me".
- Password policy: minimum 8 characters, digit and letter required. Lockout: 5 failures, 10 minutes. Built-in rate limiter on the login and register endpoints.
- Email confirmation and password reset use Identity tokens. Email delivery is not mandated (Q-08); until then reset links are written to an `IEmailSender` that logs in development. A real sender is a later decision.
- No JWT. There is no mobile or third-party API consumer in the PDF.

```mermaid
sequenceDiagram
    participant B as Browser
    participant C as AccountController
    participant A as IAccountService
    participant I as Identity (UserManager/SignInManager)
    participant D as SQL
    B->>C: POST /account/login (anti-forgery token)
    C->>C: ModelState valid?
    C->>A: SignInAsync(email, password)
    A->>I: PasswordSignInAsync(lockout on)
    I->>D: read user, roles
    I-->>A: result
    A-->>C: Succeeded / LockedOut / Failed / Deactivated
    C-->>B: redirect by role (cookie set)
```

A deactivated user (BR-26) is refused in `IAccountService` via `ApplicationUser.IsActive` and `SecurityStamp` rotation so existing cookies stop working.

## 2. Roles

Roles are Identity roles: `Student`, `Instructor`, `Admin`. A user holds one role (A-15, BR-29). Guest is the unauthenticated state.

| Concern | Decision |
|---|---|
| Role assignment at registration | Always `Student`. |
| Becoming an Instructor | Student submits an application (flag on `InstructorProfile`), Admin approves, `IAccountService` swaps the role. **Proposed, pending Q-07.** |
| First Admin | Seeded at startup from configuration (`Seed:AdminEmail`, password from secret store). No public path creates an Admin (FR-AUTH-08). |

## 3. Authorization (two levels)

**Level 1, coarse (Web).** Declarative authorization policies on controllers and areas. `Areas/Instructor` inherits `InstructorOnly`: an authenticated Instructor role claim plus a current database Instructor role, active account, confirmed email and Approved instructor profile are required. This policy is enforced irrespective of the instructor verification feature switch and does not require a new application from legacy approved instructors. `Areas/Admin` requires Admin, learning and cart actions require Student. Anonymous: catalog, course details, certificate verification, login, register, Stripe webhook. Private instructor-owned course thumbnails also require the InstructorOnly policy; public published-thumbnail rules remain unchanged.

**Level 2, resource ownership (Services).** Role checks are not enough, because an instructor must edit only their own courses and a student must read only their own data (NFR-SEC-04). Each service method that touches an owned resource receives the current user from `ICurrentUser` (id, role, interface in Services, implemented in Web over `HttpContext`) and verifies:

| Resource | Rule |
|---|---|
| Course and content | `course.InstructorId == user.InstructorId` or role Admin (preview and approval actions are role specific, see matrix) |
| Lesson media URL | Enrolled, or owner, or Admin, or free preview (Q-21) — `IMediaAccessService` |
| Notes, bookmarks, cart, orders, attempts, reviews, certificates | `userId` equals the caller |
| Q&A question | Enrolled student posts; owner instructor or Admin answers |

Violations throw `ForbiddenException`; a missing resource throws `NotFoundException`. For another user's resource, services throw `NotFoundException` rather than `Forbidden` to avoid leaking existence.

Policies are used only where they add clarity: `CanManageCourse` is **not** an `IAuthorizationHandler`, because it needs a database lookup and the service already holds the course; one code path is simpler than two.

## 4. Web security controls

| Control | How | Req |
|---|---|---|
| CSRF | `AutoValidateAntiforgeryToken` global filter; JSON calls send the token in a header; the Stripe webhook is exempt and uses a signature | NFR-SEC-05 |
| XSS | Razor encodes by default; notes, reviews, Q&A and announcements are rendered as text, never `Html.Raw`; Content-Security-Policy header restricts scripts to self and the pinned library paths | NFR-SEC-05 |
| SQL injection | EF Core parameterization only; no raw SQL string concatenation | NFR-SEC-05 |
| Transport | HTTPS redirection and HSTS | NFR-SEC-07 |
| Secrets | `dotnet user-secrets` locally; App Service application settings in Azure (Key Vault reference is optional) | NFR-SEC-06 |
| Card data | Stripe Checkout hosted page; EduHub never receives card numbers | NFR-SEC-02 |
| Webhook | Signature verified with the endpoint secret; idempotent by event id | NFR-SEC-08 |
| Certificate codes | `RandomNumberGenerator`, 12 characters from an unambiguous alphabet | NFR-SEC-09 |
| Upload validation | Declared and sniffed content type, extension allow-list, size cap checked before issuing the upload SAS | FR-VID-06 |
