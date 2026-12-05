# EduHub — Non-Functional Requirements

Part of the [SRS](SRS.md) package. Tags: `[PDF]` stated · `[INF]` inferred · `[PROP]` proposed (targets are suggestions, because the PDF gives no numbers) · `[OPEN]` unresolved.

## 1. Architecture and patterns (ARCH)

| ID | Requirement | Tag | Source |
|---|---|---|---|
| NFR-ARCH-01 | The solution shall be N-Tier with three projects: `EduHub.Web` (presentation), `EduHub.Services` (business logic), `EduHub.Data` (data access). | `[PDF]` | P1, W1-01 |
| NFR-ARCH-02 | All database access shall go through repositories in `EduHub.Data`. | `[PDF]` | P2, W1-03 |
| NFR-ARCH-03 | A Unit of Work shall group multi-entity changes into one transaction (e.g. order + payment + enrollment). | `[PDF]` | P3, W1-D2 |
| NFR-ARCH-04 | Pricing and discount calculation shall use the Strategy pattern, with a strategy per pricing rule. | `[PDF]` | P4 |
| NFR-ARCH-05 | Progress tracking and notifications shall use the Observer pattern. | `[PDF]` | P5 |
| NFR-ARCH-06 | Dependency Injection shall be used in all layers for testability and maintainability. | `[PDF]` | P6 |
| NFR-ARCH-07 | Dependencies shall point one way: Web → Services → Data. Web shall not reference repositories or the DbContext directly. | `[INF]` | W1-01 |

## 2. Technology (TECH)

| ID | Requirement | Tag | Source |
|---|---|---|---|
| NFR-TECH-01 | Web application on ASP.NET Core MVC. | `[PDF]` | T1 |
| NFR-TECH-02 | Persistence with Entity Framework Core, schema managed by migrations. | `[PDF]` | T2, W1-02 |
| NFR-TECH-03 | Identity and role management with ASP.NET Identity. | `[PDF]` | T3 |
| NFR-TECH-04 | Video storage in Azure Blob Storage. | `[PDF]` | T4 |
| NFR-TECH-05 | Payments with Stripe. | `[PDF]` | T5 |
| NFR-TECH-06 | Certificate PDFs with **iText 7+**, approved replacement for deprecated iTextSharp (D-02, CON-02). | `[PDF]` substitution approved | T6 |
| NFR-TECH-07 | Video playback with Video.js. | `[PDF]` | T7 |
| NFR-TECH-08 | Progress.js used for progress indicators (meaning unresolved, Q-14, CON-03). | `[PDF]` `[OPEN]` | T8 |
| NFR-TECH-09 | UI built with Bootstrap 5. | `[PDF]` | T9 |
| NFR-TECH-10 | Hosting on Microsoft Azure. | `[PDF]` | T10 |
| NFR-TECH-11 | Charts with Chart.js. | `[PDF]` | T11 |
| NFR-TECH-12 | Target framework .NET 10 LTS (approved, D-03). | approved | — |
| NFR-TECH-13 | SQL Server as the database engine (Azure SQL when hosted). | `[INF]` `[OPEN]` Q-10 | CON-12 |
| NFR-TECH-14 | FFmpeg runs video compression and thumbnails in a background job (approved, D-04). | approved | W2-06, W2-07 |

## 3. Security (SEC)

| ID | Requirement | Tag | Source |
|---|---|---|---|
| NFR-SEC-01 | Video access shall use short-lived signed URLs issued only to authorized users; blob containers shall not be public. | `[PDF]` signed URLs; expiry `[INF]` | W2-08 |
| NFR-SEC-02 | Card data shall never touch EduHub servers; Stripe-hosted payment pages or fields are used. | `[INF]` | W3-07 |
| NFR-SEC-03 | Passwords shall be hashed by ASP.NET Identity with a lockout and password policy. | `[INF]` | T3 |
| NFR-SEC-04 | Authorization shall be enforced server-side on every action, including ownership checks (an instructor edits only their own courses; a student reads only their own data). | `[INF]` | W1-04 |
| NFR-SEC-05 | The system shall protect against CSRF, XSS (notes, reviews, Q&A, announcements are user content), and SQL injection; all input shall be validated. | `[INF]` | — |
| NFR-SEC-06 | Secrets (Stripe keys, storage keys, connection strings) shall not be in source control; use user-secrets locally and Azure configuration or Key Vault when hosted. | `[INF]` | — |
| NFR-SEC-07 | All traffic shall use HTTPS. | `[INF]` | W4-16 |
| NFR-SEC-08 | Stripe webhooks shall be verified by signature, and processed idempotently. | `[INF]` | W3-07 |
| NFR-SEC-09 | Certificate verification codes shall be unguessable (cryptographically random). | `[INF]` | W4-03 |

## 4. Performance and scalability (PERF)

| ID | Requirement | Tag | Source |
|---|---|---|---|
| NFR-PERF-01 | Caching strategies shall be implemented (e.g. category tree, course listing, ratings aggregates). | `[PDF]` | W4-20 |
| NFR-PERF-02 | Video shall be delivered through a CDN. | `[PDF]` | W4-17 |
| NFR-PERF-03 | Performance testing shall be performed and findings acted on. | `[PDF]` | W4-19 |
| NFR-PERF-04 | Suggested targets: browsing page p95 server time under 500 ms with 1,000 courses; video start under 3 s on a typical connection. | `[PROP]` | — |
| NFR-PERF-05 | Long operations (video processing, certificate generation) shall run in the background so requests do not block. | `[INF]` | W2-06 |

## 5. Availability and reliability (AVL)

| ID | Requirement | Tag | Source |
|---|---|---|---|
| NFR-AVL-01 | Failed background jobs shall be retried and surface a visible failed state. | `[INF]` | W2-06 |
| NFR-AVL-02 | Payment and enrollment shall be consistent: no payment without enrollment and no paid enrollment without payment (transactional, idempotent). | `[INF]` | W3-07 |
| NFR-AVL-03 | Errors shall be logged with enough context to diagnose them. | `[PROP]` | — |

## 6. Usability and accessibility (USAB)

| ID | Requirement | Tag | Source |
|---|---|---|---|
| NFR-USAB-01 | The UI shall be responsive on desktop, tablet and phone using Bootstrap 5. | `[PDF]` Bootstrap; responsiveness `[INF]` | T9 |
| NFR-USAB-02 | The UI should target WCAG 2.2 AA (keyboard navigation, captions-ready player, contrast). | `[PROP]` Q-19 | — |

## 7. Maintainability and testing (MAINT)

| ID | Requirement | Tag | Source |
|---|---|---|---|
| NFR-MAINT-01 | Business logic shall be testable without the web layer or a real database (DI). | `[PDF]` | P6 |
| NFR-MAINT-02 | Pricing strategies, progress calculation, quiz scoring and completion rules shall have automated unit tests. | `[PROP]` | — |
| NFR-MAINT-03 | Code shall follow a single naming and layering convention across the three projects. | `[INF]` | W1-01 |

## 8. Deployment (DEPLOY)

| ID | Requirement | Tag | Source |
|---|---|---|---|
| NFR-DEPLOY-01 | The application shall run on Azure App Service. | `[PDF]` | W4-16 |
| NFR-DEPLOY-02 | Media files shall be stored in Azure Blob Storage, delivered via Azure CDN. | `[PDF]` | W4-17, W4-18 |
| NFR-DEPLOY-03 | Deployment shall be repeatable from documented steps. | `[INF]` | W4-D4 |

## 9. Documentation (DOC)

| ID | Requirement | Tag | Source |
|---|---|---|---|
| NFR-DOC-01 | Architecture documentation shall be delivered. | `[PDF]` | W4-D5 |
| NFR-DOC-02 | A setup guide shall be delivered. | `[PDF]` | W4-D5 |
| NFR-DOC-03 | User guides shall be delivered (per role). | `[PDF]` | W4-D5 |
| NFR-DOC-04 | Azure deployment documentation shall be delivered. | `[PDF]` | W4-D4 |

## 10. Licensing (LIC)

| ID | Requirement | Tag | Source |
|---|---|---|---|
| NFR-LIC-01 | iText 7+ is licensed under AGPL (or commercial). The chosen licence path shall be recorded before delivery (Q-24). | `[INF]` `[OPEN]` | CON-02 |

## 11. Schedule constraint (SCOPE)

| ID | Requirement | Tag | Source |
|---|---|---|---|
| NFR-SCOPE-01 | All work shall fit the four-week plan; weekly deliverables in the PDF are the baseline and no `[PDF]` feature is dropped. | `[PDF]` | whole document |
