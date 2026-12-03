# EduHub — Decisions Register (architecture decisions, kept separate from tasks)

Status: **Awaiting approval.** Nothing here is implemented. Each decision names the first task it blocks ("Gate"). A task whose gate decision is unapproved must not start; if a decision is not answered, the **proposed default** is used and recorded in `docs/PROJECT_STATUS.md`.

Sources: `docs/architecture/README.md` (AD-*), `docs/requirements/assumptions-and-questions.md` (D-*, Q-*), ADR-0001..0014 (all still "Proposed").

## A. Already approved
| ID | Decision |
|---|---|
| D-01 | "Publish" = submit for admin approval |
| D-02 | iText 7+ replaces iTextSharp |
| D-03 | .NET 10 LTS |
| D-04 | FFmpeg in-app background job; Blob + CDN |

## B. Architecture decisions (AD) — approve or amend
| ID | Proposed default | Gate (first blocked task) |
|---|---|---|
| AD-07 / ADR-0001 | Exactly three projects; entities in Data; integrations in Services | **W1-01** |
| AD-04 / ADR-0004 | `IAccountService` wraps Identity; Web never touches Data/Identity types | **W1-09** |
| AD-11 / ADR-0013 | xUnit, NSubstitute, NetArchTest.Rules, WebApplicationFactory, LocalDB, Azurite, Playwright (outside .sln), k6 | **W1-01** |
| AD-10 | SortableJS for drag-drop; libs vendored in `wwwroot/lib` | W2-07 |
| AD-01 | App Service OS + FFmpeg shipped in publish package (Basic/Standard tier) | **W2-09** (ffmpeg path/config) and W4-13 |
| AD-03 | One 720p H.264/AAC rendition; original deleted after success | **W2-09** |
| AD-05 | In-process hosted worker, single instance | **W2-09** |
| AD-02 | 2-hour bucketed SAS shared via CDN (vs per-user SAS) | **W2-11** |
| AD-09 | In-app notifications only, 60 s polling | **W3-04** |
| AD-12 | Engagement = weekly active learners, lessons completed/week, avg watched min per active learner | **W4-08** |
| AD-06 | Certificate PDF rendered on demand, not stored | **W4-02** |
| AD-08 | Azure SQL lowest tier; verify current CDN SKU in Azure docs; EF migrations bundle in pipeline | **W4-13** |

## C. Requirement questions (Q) — default if unanswered = recommendation in assumptions doc
| Needed before | Questions |
|---|---|
| **W1-06** | Q-13 confirm entity names (A-09); Q-11 tags = admin-curated, attach to courses, filterable |
| **W1-09/W1-10** | Q-07 instructor onboarding (apply → admin approves; admin seeded from config); A-15 one role per user (BR-29); Q-19 WCAG 2.2 AA, English only; Q-14 Progress.js = library for on-page indicators (W1-04) |
| **W2-03** | Q-04 commission % (platform setting), Q-12 settings list, Q-22 single currency, Q-23 upload limits (MP4/MOV/WEBM, 2 GB) |
| **W2-05** | Q-15 re-approval only when lessons added/removed; Q-16 soft delete; Q-21 free-preview lessons |
| **W3-01** | Q-17 ≥90 % watched or ended; Q-01 completion = lessons + required quizzes |
| **W3-05** | Q-06 stacking: instructor discount → promotion → one coupon, floor 0 |
| **W3-08/09** | **Decided** (Stripe plan O1–O7, D1): Q-09 Stripe Checkout + signed webhook, test mode; Q-05 full refund revokes that order's enrollments only, partial never revokes; refund initiation optional, W4-O1; Q-04 commission 20% (`Commerce:CommissionPercent`); Q-22 currency `Commerce:Currency` (default USD) |
| **W3-11** | Q-02 unlimited retakes, best score, no gating; Q-20 fill-blank: case-insensitive, trimmed, accepted list |
| **W3-14** | Q-03 review eligibility ≥20 % progress |
| **W4-02** | Q-24 iText AGPL acceptable for academic scope (document it) |
| **W4-03** | Q-18 LinkedIn = Add-to-Profile URL + share link |
| **W4-13** | Q-10 hosted infra |

## D. Planning decisions introduced by this plan — approve or amend
| ID | Decision | Why |
|---|---|---|
| PD-01 | **Strictly sequential execution**: one task per session, one owner of each migration, a task starts only after the previous one is built, tested, reviewed and committed. No parallel branches touching `EduHub.Data`. | Prevents migration/model-snapshot conflicts and architecture drift |
| PD-02 | The 14-week frontend roadmap (`frontend-implementation-plan.md` §11) is re-sliced into **vertical slices**: each feature task ships its own controllers/views/JS. Shared layouts, tokens and partials are built once in W1-04. | Four-week schedule |
| PD-03 | **Free enrollment (W2-10) and admin course approval (W2-13) are pulled forward** from W3/W4. | Enables a real end-to-end path (create → approve → enroll → stream) from Week 2 |
| PD-04 | Instructor and Admin screens have no Figma design. **Docs-only design-proposal tasks (W2-01, W3-16) gate their UI tasks** (per CLAUDE.md). Proposals reuse Student-workspace patterns. | CLAUDE.md frontend rule |
| PD-05 | **Fake-first externals**: every external service sits behind an interface with a local fake/emulator; real adapters are verified once manually in test mode. See MASTER_PLAN §6. | Cost, determinism, no secrets in CI |
| PD-06 | **Admin seeding**: admin account is created by an idempotent startup seeder reading user-secrets/app settings; categories and sample courses use `HasData`. This **amends** `migration-strategy.md` §3, which says HasData with a precomputed password hash and no startup seeding. | A password hash derived from configuration committed in a migration conflicts with CLAUDE.md "never hardcode passwords"; HasData cannot read secrets |
| PD-07 | Revenue panels of FR-COURSE-06 and FR-AUTH-06 earnings are delivered in W3-15, after orders exist; W2-14 ships enrollment statistics only (no placeholder UI). | No placeholders in completed features |
| PD-08 | Optional/Could items (refund, admin review removal, certificate revoke, perf targets) are scheduled last as `W4-O*` and cut first. | Schedule triage |

## E. Known conflicts found while planning (docs to correct, no code impact)
- `docs/PROJECT_STATUS.md` (old) said architecture docs were "pending" and the next step was "Prompt 05"; architecture/ADR/database docs now exist. Replaced by the new status file.
- `docs/architecture/README.md` says CLAUDE.md contains "graphify rules only"; the project `CLAUDE.md` now holds full project rules. Treat project `CLAUDE.md` as authoritative.
- `frontend-implementation-plan.md` (14 weeks) vs the four-week PDF schedule: resolved by PD-02.
