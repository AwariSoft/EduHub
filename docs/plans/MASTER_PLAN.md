# EduHub — Master Development Plan

Status: **Draft for approval. No code may be written until approved.**
Inputs: `docs/requirements/*` (123 FRs), `docs/architecture/*`, `docs/decisions/ADR-*`, `docs/database/*`, `docs/design/*`, `CLAUDE.md`.
Companion files: [DECISIONS_REGISTER.md](DECISIONS_REGISTER.md) · [phase-0](phase-0-setup.md) · [phase-1](phase-1-foundation.md) · [phase-2](phase-2-instructor-content.md) · [phase-3](phase-3-learning-commerce.md) · [phase-4](phase-4-completion-admin-deploy.md) · [../PROJECT_STATUS.md](../PROJECT_STATUS.md)

## 1. How the plan works
- **63 tasks** (1 setup, 11 + 17 + 16 + 15 in W1–W4, 3 optional), each a bounded vertical slice (service + data + controller/views + tests). Full spec of every task lives in its phase file; this file is the index.
- **Execution is strictly sequential** (PD-01). One task per session. Next task = first not-done row in the index whose dependencies and gate decisions are satisfied.
- **Task workflow** (CLAUDE.md): read PROJECT_STATUS + phase file → inspect existing code → write failing test → implement → build + run tests → review (security, duplication) → update PROJECT_STATUS → commit.
- **Schedule** follows the PDF weeks; no scope removed. Phase 0 is half a day before Week 1.

| Phase | Week | Theme | Tasks |
|---|---|---|---|
| 0 | pre-W1 | Approvals, environment | P0-01 |
| 1 | W1 | Foundation, auth, data, catalog | W1-01 … W1-11 |
| 2 | W2 | Course workflow, builder, video, Q&A | W2-01 … W2-17 |
| 3 | W3 | Learning, commerce, quizzes, reviews | W3-01 … W3-16 |
| 4 | W4 | Certificates, admin, analytics, hardening, Azure, docs | W4-01 … W4-15, W4-O1…O3 |

## 2. Scope triage (SRS §9 tiers; used only if time runs short, cut from the bottom)
- **Tier 1** (must finish): W1 all, course CRUD/builder, upload/playback, enrollment, progress, Stripe.
- **Tier 2**: quizzes, reviews, certificates, admin approval.
- **Tier 3** (cut first): W2-17 bulk upload, W3-03 notes/bookmarks, W4-03 LinkedIn part, W4-08 engagement chart, W4-11 tuning depth, then `W4-O*`.
- Never cut: tests, security checks, W4-13/14 deployment, W4-15 documentation (PDF deliverables).

## 3. Task index (execution order)
Cols: **Risk** L/M/H · **Mig** = EF migration owned by the task · **Mock** = develop locally with fake/emulator/test creds · Tier.

### Phase 0
| ID | Title | Reqs | Deps | Risk | Mig | Mock | Tier |
|---|---|---|---|---|---|---|---|
| P0-01 | Approve decisions, verify environment | — | — | L | — | — | 1 |

### Phase 1 — Week 1
| ID | Title | Reqs | Deps | Risk | Mig | Mock | Tier |
|---|---|---|---|---|---|---|---|
| W1-01 | Solution skeleton, DI composition, health endpoint | NFR-ARCH-01/06, W1-D1 | P0-01 | L | — | — | 1 |
| W1-02 | Architecture tests (dependency rules) | NFR-ARCH-07 | W1-01 | L | — | — | 1 |
| W1-03 | Cross-cutting: IClock, ICurrentUser, exceptions, errors, logging | NFR-MAINT, ADR-0011 | W1-01 | L | — | — | 1 |
| W1-04 | Frontend foundation: tokens, layouts, partials, JS shell | NFR-USAB-01/02 | W1-01 | M | — | — | 1 |
| W1-05 | Data foundation: AppDbContext, Identity, Repository, UoW | FR-AUTH-02, NFR-ARCH-02/03 | W1-03 | M | M01 | LocalDB | 1 |
| W1-06 | Catalog + profile entities | FR-COURSE-02/09, FR-CAT-05, FR-AUTH-05/06 | W1-05 | M | M02 | LocalDB | 1 |
| W1-07 | Learning-core entities (Enrollment, LessonProgress, Review) | FR-ENR-02 | W1-06 | M | M03 | LocalDB | 1 |
| W1-08 | Seed: categories, sample courses (migration) + admin seeder | FR-CAT-09, FR-AUTH-08 | W1-07 | M | M04 | user-secrets | 1 |
| W1-09 | Account service + register/login/logout/reset UI | FR-AUTH-01..04 | W1-04, W1-08 | M | — | dev email sink | 1 |
| W1-10 | Instructor application, roles, profiles | FR-AUTH-05/06/07 | W1-09 | M | — | — | 1 |
| W1-11 | Catalog browse, search, filter, category nav, course detail | FR-CAT-01..04/06..08 | W1-08, W1-04 | M | — | — | 1 |

### Phase 2 — Week 2
| ID | Title | Reqs | Deps | Risk | Mig | Mock | Tier |
|---|---|---|---|---|---|---|---|
| W2-01 | Design proposal: instructor workspace + builder (docs) | CLAUDE.md | W1-11 | L | — | — | 1 |
| W2-02 | Domain-event infrastructure (Observer) | FR-LRN-08, NFR-ARCH-05 | W1-05 | M | — | — | 1 |
| W2-03 | Platform settings entity + service | FR-ADM-07 (data), BR-20 | W1-08 | L | M05 | — | 1 |
| W2-04 | Media storage adapter (Blob/Azurite, SAS) | FR-VID-01, NFR-TECH-04 | W1-03 | M | — | Azurite | 1 |
| W2-05 | Course service + lifecycle state machine | FR-COURSE-01..05, FR-BLD-03/04/06 | W2-02, W2-03, W1-10 | H | — | — | 1 |
| W2-06 | Instructor workspace shell + course create/edit UI | FR-COURSE-01..03/10 | W2-01, W2-04, W2-05 | M | — | Azurite | 1 |
| W2-07 | Sections/lessons service + drag-drop builder | FR-COURSE-08/09, FR-BLD-01/08 | W2-06 | M | — | — | 1 |
| W2-08 | VideoAsset + direct-to-Blob upload UI | FR-VID-01/05/06 | W2-07, W2-04 | H | M06 | Azurite | 1 |
| W2-09 | FFmpeg processing worker + auto thumbnail | FR-VID-02/03 | W2-08 | H | — | ffmpeg local; FakeVideoProcessor in tests | 1 |
| W2-10 | Free enrollment | FR-ENR-01/02, FR-PAY-05 | W2-05 | L | — | — | 1 |
| W2-11 | Secure streaming endpoint + learn-page shell | FR-VID-04/07, FR-LRN-01/06 | W2-09, W2-10 | H | — | Azurite, no CDN | 1 |
| W2-12 | Course preview + submit for approval | FR-BLD-02/07, BR-04 | W2-09, W2-11 | M | — | — | 1 |
| W2-13 | Admin course approval workflow | FR-ADM-02/08, FR-CAT-06 | W2-12 | M | M07 | — | 2 |
| W2-14 | Instructor dashboard: enrollment statistics | FR-COURSE-06/07/10 (enrollment part) | W2-10, W2-06 | L | — | — | 1 |
| W2-15 | Course Q&A | FR-QA-01/02 | W2-11 | M | M08 | — | 1 |
| W2-16 | Course announcements | FR-ANN-01/02 | W2-11 | L | M09 | — | 1 |
| W2-17 | Bulk lesson-video upload | FR-BLD-05 | W2-09 | M | — | Azurite | 3 |

### Phase 3 — Week 3
| ID | Title | Reqs | Deps | Risk | Mig | Mock | Tier |
|---|---|---|---|---|---|---|---|
| W3-01 | Progress service + events | FR-LRN-02/03/08, BR-11/12 | W2-11, W2-02 | M | — | — | 1 |
| W3-02 | Learning player UI (Video.js, resume, progress bar, Progress.js) | FR-LRN-01/07/09/10, FR-LRN-03 | W3-01 | M | — | — | 1 |
| W3-03 | Notes and bookmarks | FR-LRN-04/05 | W3-02 | L | M10 | — | 3 |
| W3-04 | Notifications (observers + in-app bell) | FR-NOT-01/02, FR-ADM-09 | W3-01, W2-13, W2-15, W2-16 | M | M11 | — | 2 |
| W3-05 | Pricing strategies + Promotion/Coupon entities | FR-PAY-02/03/04 | W2-05 | H | M12 | — | 1 |
| W3-06 | Coupon and promotion admin CRUD | FR-PAY-02/03 | W3-05 | L | — | — | 1 |
| W3-07 | Shopping cart | FR-CART-01..03 | W3-05, W2-10 | M | M13 | — | 1 |
| W3-08 | Orders + checkout orchestration (fake gateway) | FR-PAY-05/08/09, BR-09/10 | W3-07 | H | M14 | FakePaymentGateway | 1 |
| W3-09 | Stripe gateway + idempotent webhook | FR-PAY-01/08/09/11 | W3-08 | H | — | Stripe test mode + CLI | 1 |
| W3-10 | Purchase history + receipts | FR-PAY-06/07 | W3-09 | L | — | — | 1 |
| W3-11 | Quiz domain, grading strategies, attempts | FR-QUIZ-02..10 | W2-07, W3-01 | H | M15 | — | 2 |
| W3-12 | Instructor quiz builder UI | FR-QUIZ-01/06 | W3-11 | M | — | — | 2 |
| W3-13 | Student quiz-taking + results UI | FR-QUIZ-05/07/10 | W3-11, W3-02 | M | — | — | 2 |
| W3-14 | Reviews and ratings | FR-REV-01..06/08, FR-CAT-07 | W3-01 | M | M16 | — | 2 |
| W3-15 | Instructor revenue and earnings | FR-COURSE-06, FR-AUTH-06, BR-20 | W3-09, W3-14 | M | — | — | 1 |
| W3-16 | Design proposal: admin workspace + analytics (docs) | CLAUDE.md | W3-15 | L | — | — | 1 |

### Phase 4 — Week 4
| ID | Title | Reqs | Deps | Risk | Mig | Mock | Tier |
|---|---|---|---|---|---|---|---|
| W4-01 | Completion rule + certificate issuance (observer) | FR-CERT-02/03/06, BR-13/18/19 | W3-01, W3-11 | H | M17 | — | 2 |
| W4-02 | Certificate PDF (iText 7+) + download | FR-CERT-01/07 | W4-01 | M | — | — | 2 |
| W4-03 | Public verification page + LinkedIn share | FR-CERT-04/05 | W4-01 | L | — | — | 2 |
| W4-04 | Admin user management | FR-ADM-01, BR-26 | W3-16 | M | — | — | 2 |
| W4-05 | Admin categories and tags | FR-ADM-03/04, FR-CAT-05 | W3-16 | L | — | — | 2 |
| W4-06 | Admin platform settings UI | FR-ADM-07 | W2-03, W3-16 | L | — | — | 2 |
| W4-07 | Sales + revenue analytics (Chart.js) | FR-ADM-05/06, FR-ANL-01/03/05/06 | W3-15, W3-16 | M | — | — | 2 |
| W4-08 | Completion + engagement analytics | FR-ANL-02/04 | W4-07 | M | — | — | 3 |
| W4-09 | Admin dashboard | FR-ADM-10, FR-ANL-07 | W4-04..W4-08 | M | — | — | 2 |
| W4-10 | Caching | FR-DEP-05, NFR-PERF-01 | W4-09 | M | — | — | 1 |
| W4-11 | Performance testing and optimization | FR-DEP-04, NFR-PERF-03 | W4-10 | M | M18 (if indexes) | k6 local | 1 |
| W4-12 | Security, accessibility, E2E hardening | NFR-SEC, NFR-USAB-02 | W4-11 | M | — | — | 1 |
| W4-13 | CI/CD + deployment assets (authored locally) | FR-DEP-06, NFR-DEPLOY-03 | W4-12 | M | — | no cloud calls | 1 |
| W4-14 | Azure deployment (**paid — approval required**) | FR-DEP-01/02/03, FR-VID-07 | W4-13 | H | bundle | real Azure | 1 |
| W4-15 | Documentation set | NFR-DOC-01..04 | W4-14 | L | — | — | 1 |
| W4-O1 | Admin-initiated refund (optional) | FR-PAY-10 | W3-09 | M | M19 (if needed) | Stripe test | 3 |
| W4-O2 | Admin removes reviews (optional) | FR-REV-07 | W3-14 | L | — | — | 3 |
| W4-O3 | Certificate revocation (optional) | FR-CERT-08 | W4-03 | L | — | — | 3 |

## 4. Global Definition of Done (every task; phase files add task-specific items)
1. Acceptance criteria listed in the task pass; related `AC-<FR-ID>` from `docs/requirements/acceptance-criteria.md` are covered by tests whose names contain the id.
2. `dotnet build` succeeds with warnings as errors; `dotnet test` green (unit + architecture + the task's integration tests).
3. Authorization (role + ownership/enrollment) and server-side validation verified by tests; antiforgery on POST; no overposting (view models only); no entity returned to views.
4. UI tasks: desktop/tablet/mobile checked (390/768/1440); loading, empty, validation, error, success states present; keyboard + semantic HTML checked (WCAG 2.2 AA).
5. Migrations reviewed (generated SQL read), additive, FR/BR ids in the header comment, applied only to LocalDB.
6. No secrets in repo/logs; no placeholder code; no duplicate logic.
7. `docs/PROJECT_STATUS.md` updated (task moved to Completed, limitations listed); committed.

## 5. Migration ledger (ordered; one owner each; never edited after merge)
M01 Identity · M02 CatalogProfiles · M03 LearningCore · M04 SeedCatalog · M05 PlatformSettings · M06 VideoAsset · M07 ApprovalDecision · M08 QaThreads · M09 Announcements · M10 NotesBookmarks · M11 Notifications · M12 PromotionsCoupons · M13 Cart · M14 OrdersPayments · M15 Quizzes · M16 ReviewVotes · M17 Certificates · M18 PerfIndexes (conditional) · M19 Refunds (conditional).
Rules: each task regenerates nothing from earlier ones; before starting a task with a migration, `git status` must be clean and `dotnet ef migrations list` must match the ledger; model-snapshot conflicts are resolved by re-sequencing, never by hand-editing the snapshot.

## 6. Local-first development: mocks, emulators, test credentials
| External | Interface (Services) | Local approach | Real verification |
|---|---|---|---|
| SQL Server | EF Core | LocalDB / SQL Express (real SQL Server per CLAUDE.md) | Azure SQL in W4-14 |
| Azure Blob | `IMediaStorage` | Azurite | W4-14 |
| Azure CDN | config `Media:CdnBaseUrl` (empty = direct Blob URL) | none | W4-14 (SKU verified, Q-10) |
| FFmpeg | `IVideoProcessor` | real ffmpeg on dev machine; `FakeVideoProcessor` in tests | W2-09 manual run |
| Stripe | `IPaymentGateway` | `FakePaymentGateway` (W3-08), then Stripe test keys in user-secrets + Stripe CLI (W3-09); webhook tests use signed fixtures | test mode only (A-05) |
| Email | `IEmailSender` | dev sink writing to log/`App_Data/outbox` | none planned (AD-09 in-app only) |
| iText | `ICertificatePdfRenderer` | real library, local | — |
| Time | `IClock` | fake clock in tests | — |
| App Insights | ILogger | console/file | W4-14 |

No task may call paid cloud services before W4-14. Secrets: `dotnet user-secrets` locally; App Service settings/Key Vault in Azure.

## 7. Risk register (top items)
| Risk | Mitigation (task) |
|---|---|
| Scope vs four weeks (CON-09) | Tier triage §2; vertical slices; no parallel work |
| FFmpeg on App Service / dev machine unverified | P0-01 checks local; W2-09 keeps `IVideoProcessor`; AD-01 decided before W2-09 |
| CDN SKU unverified (CON-08) | `CdnBaseUrl` config makes CDN optional; verify in W4-13 via Azure docs |
| Payment correctness/idempotency | Server-computed price, signed webhook, unique indexes, UoW; W3-08/09 are High risk with dedicated tests |
| Instructor/Admin UI has no Figma | PD-04 design-proposal tasks |
| Design tokens only partial | Bootstrap defaults + `eduhub-variables.css`; refine later (W1-04) |
| iText AGPL | Q-24 gate before W4-02 |
| Single-instance assumptions (cache, worker, observers) | Documented in W4-10/W4-15 |
