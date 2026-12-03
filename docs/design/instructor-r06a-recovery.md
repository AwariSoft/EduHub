# R06-A — Instructor workspace recovery candidate

Baseline: recovery/landing-r03 after R05.1 and theme correction; ancestor 725567a. The exact latest commit hash was not provided. This patch checks the touched files against the original source archive and does not replace files changed in R03–R05.1.

Design: current Figma rIcoWLJU7zcDSsrV9ME6Jf contains no dedicated instructor frames in the inspected page. This is a design-system adaptation using the existing workspace shell, existing local landing brand.svg, purple/navy tokens, Bootstrap and Font Awesome, not a pixel-perfect implementation of a separate instructor frame. Earlier instructor designs were not retrieved in this slice.

## Included
- Instructor-scoped responsive layout styling and role-aware active navigation. Public layouts untouched.
- Dashboard course totals, distinct learners with active/completed access, enrollment counts, recently updated courses, internal recorded earnings grouped by currency (paid/refunded/partially refunded order item snapshot less recorded instructor refund reversals). No payout claim. Historical soft-deleted course financial records are not joined through Course.
- Owned course search and status filtering, cards, task-specific course chooser, create/edit links and curriculum/preview links.
- Read-only paged roster with active/completed enrollments only; owner and approved instructor checks via existing CourseService. Only display name, status and enrollment date are shown.
- Existing curriculum forms and drag-and-drop endpoints retained; Q&A, announcement and profile links and presentation retained.
- Three new focused HTTP integration tests in CurriculumBuilderTests covering roster visibility/ownership, dashboard/search and ledger net/refund/pending exclusion.

## Deferred and not accepted
- Course submission, approval transitions and admin publication: no functional submission backend exists in the base source. Do not manually publish courses or bypass approval. Requires separate R06-B with explicit lifecycle/readiness rules, authorization, concurrency and tests.
- Video upload/thumbnail delivery, bulk uploads, lesson playback: R07/Prompt 19. Course artwork here is a neutral icon, not a fake thumbnail.
- Instructor pricing discounts management, expanded analytics, dedicated student progress reporting, messaging, and account-security layout enhancements: subsequent scoped work. Existing price input and existing commerce services untouched.
- No migration, seed, payment mutation, external asset download or Git push.
- Compilation, SQL translation, new tests and browser responsive acceptance must occur locally. No .NET SDK or Windows SQL Server runtime available in preparation environment.
