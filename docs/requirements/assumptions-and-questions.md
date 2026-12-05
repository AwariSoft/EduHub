# EduHub — Assumptions, Inconsistencies and Open Questions

Source of truth: `docs/source/EduHub_ProjectDetails.pdf` (the "PDF"). Part of the [SRS](SRS.md) package.

Provenance tags: `[PDF]` stated in the PDF · `[INF]` inferred from necessary behavior · `[PROP]` proposed improvement · `[OPEN]` unresolved.

---

## 1. Decisions already approved by the product owner

| ID | Topic | Decision | Effect |
|---|---|---|---|
| D-01 | Publish vs approval (CON-01) | Approval required. "Publish" submits the course for admin review; it is visible only after approval. | FR-BLD-04, FR-ADM-02, BR-01 |
| D-02 | Deprecated iTextSharp (CON-02) | Substitute **iText 7+** (maintained successor of iTextSharp). Recorded as an approved deviation, not silently swapped. | NFR-TECH-06, NFR-LIC-01 |
| D-03 | .NET target | **.NET 10 LTS**, ASP.NET Core MVC. | NFR-TECH-12 |
| D-04 | Video pipeline | **FFmpeg** in an in-app background job; output stored in Azure Blob Storage, served through Azure CDN. | FR-VID-02, FR-VID-03, NFR-TECH-14 |

---

## 2. Inconsistencies and gaps in the PDF

| ID | Finding | Status | Handling |
|---|---|---|---|
| CON-01 | W2 says "Save as draft or **publish immediately**"; W4 requires a "**course approval workflow** for quality control". These cannot both hold literally. | Resolved (D-01) | Instructor "Publish" = submit for review. Draft stays private. |
| CON-02 | W4 mandates **iTextSharp**, which is deprecated and end-of-life (no security fixes). | Resolved (D-02) | iText 7+. Licence note in NFR-LIC-01 / Q-24. |
| CON-03 | Tech list writes "**Progress. js**". It is unclear whether this means the Progress.js library (a UI progress/loading widget) or a general course progress bar. | `[OPEN]` Q-14 | FR-LRN-09 records the library as mandated; the course-completion bar is FR-LRN-03 regardless. |
| CON-04 | Week-1 DB list names 9 entities, but the features need many more (Cart, Order, Payment, Coupon, Quiz, Question, Attempt, Note, Bookmark, Q&A, Announcement, Certificate, Tag, Notification, PlatformSetting, Review vote). | Resolved `[INF]` | Extra entities are required by `[PDF]` features and listed in the SRS data-entity table. |
| CON-05 | Discounts are set by the instructor (W2) and again as coupons/promotions (W3, Strategy Pattern). Order of application and stacking are undefined. | `[OPEN]` Q-06 | BR-06 states a proposed precedence. |
| CON-06 | W4 asks for "category and **tag** management", but no tag entity or use is described anywhere. | `[OPEN]` Q-11 | FR-ADM-04 recorded; semantics unresolved. |
| CON-07 | The Observer Pattern is mandated "for tracking student progress and triggering **notifications**", but no notification channel or trigger list is given. | `[OPEN]` Q-08 | FR-NOT-01 (pattern) is `[PDF]`; FR-NOT-02 (channel) is `[OPEN]`. |
| CON-08 | The PDF names "Azure CDN" and video "processing", but Azure Media Services is retired and classic Azure CDN SKUs have been retired or consolidated. | `[OPEN]` Q-10 | FFmpeg approach chosen (D-04). The current CDN SKU must be verified against Azure docs before the deployment design is frozen. |
| CON-09 | The scope (every bullet in [traceability-matrix.md](traceability-matrix.md) section A, 123 functional requirements in total) is very large for four weeks. | Noted | Scope is **preserved**. `[PROP]` build-order tiers in SRS §9 reduce risk without removing anything. |
| CON-10 | Stripe: the PDF gives no integration style (Checkout vs Elements), webhook handling, refunds, currency, or test/live mode. | `[OPEN]` Q-09, Q-05, Q-22 | Needs decision before Week 3. |
| CON-11 | Instructor onboarding (self-register vs admin grant) and first-admin creation are unspecified. | `[OPEN]` Q-07 | FR-AUTH-07 / FR-AUTH-08. |
| CON-12 | "Microsoft Azure" is mandated, but no hosted database is named. EF Core needs a provider. | `[OPEN]` Q-10 | Assumption A-02/A-03: SQL Server locally, Azure SQL when hosted. |
| CON-13 | W1 deliverable is a **course browsing page**, but courses cannot be created until W2. | Resolved `[INF]` | Week 1 needs seeded sample courses (FR-CAT-09). |
| CON-14 | W1 DB list says instructor profiles "and earnings", but no commission or payout rule exists. | `[OPEN]` Q-04 | FR-AUTH-06 and BR-20. |
| CON-15 | The system depends on paid or account-gated cloud services (Azure, Stripe). | Noted | Use Stripe test mode and the lowest Azure SKUs. See A-05. |
| CON-16 | "Respond to student questions in Q&A" is required, but students posting questions is never stated. | Resolved `[INF]` | FR-QA-02. |
| CON-17 | **Extraction gap:** in the text extracted from the PDF, the Week-1 database-design table names are missing; only their descriptions survive. | `[OPEN]` Q-13 | Names were reconstructed from descriptions (A-09). Please confirm against the PDF visually. |

---

## 3. Assumptions

| ID | Assumption | Tag |
|---|---|---|
| A-01 | Target framework is .NET 10 LTS (D-03). | approved |
| A-02 | Database engine is SQL Server; development uses local SQL Server Express or LocalDB (both present on the dev machine). | `[INF]` |
| A-03 | Hosted database is Azure SQL Database. | `[OPEN]` Q-10 |
| A-04 | Videos are compressed with FFmpeg in a background job (D-04). | approved |
| A-05 | Stripe runs in **test mode** only; no real charges. | `[PROP]` |
| A-06 | One currency for the whole platform. | `[OPEN]` Q-22 |
| A-07 | UI language is English, left-to-right. | `[PROP]` Q-19 |
| A-08 | "Publish" means submit for approval (D-01). | approved |
| A-09 | Week-1 entity names: Course, Section, Lesson, Category (self-referencing for subcategories), InstructorProfile, StudentProfile, Enrollment, LessonProgress, Review. | `[INF]` Q-13 |
| A-10 | Each course has exactly one owning instructor (no co-instructors). | `[INF]` |
| A-11 | Tags attach to courses. | `[OPEN]` Q-11 |
| A-12 | The four weekly deliverables in the PDF are the scope baseline. | `[PDF]` |
| A-13 | This phase produces documents only; no application code. | instruction |
| A-14 | Roles are Guest (unauthenticated), Student, Instructor, Admin. "Guest" is added because browsing precedes login. | `[INF]` |
| A-15 | A user holds one role at a time. | `[OPEN]` Q-07 |

---

## 4. Open questions requiring product-owner approval

Each lists options, my recommendation and what it affects. "Needed by" is the week where the answer blocks work.

| ID | Question | Options | Recommendation | Affects | Needed by |
|---|---|---|---|---|---|
| Q-01 | **Course completion rule.** What makes a course "completed" (drives the certificate)? | (a) all lessons completed; (b) all lessons completed **and** all quizzes passed | (b) | FR-CERT-06, BR-13 | W3 |
| Q-02 | **Quiz retakes.** Unlimited retakes, capped, or none? Does a failed quiz block later lessons? | unlimited / capped N / none; gate yes/no | Unlimited retakes, no lesson gating; best score counts | FR-QUIZ-08, BR-15 | W3 |
| Q-03 | **Review eligibility.** Who may review? | any enrolled student / enrolled with ≥X% progress / completed only | Enrolled with ≥20% progress; one review per course | FR-REV-05, BR-16 | W3 |
| Q-04 | **Instructor earnings.** Is there a platform commission? What is the formula? | 100% to instructor / fixed % commission (value from platform settings) | **Decided (plan O1):** fixed 20% platform commission (instructor earns 80%), set by `Commerce:CommissionPercent`, snapshotted per order item | FR-AUTH-06, FR-ANL-03, BR-20 | W2 |
| Q-05 | **Refunds.** Supported? | none / admin-initiated Stripe refund | **Decided (plan O2/O3):** a confirmed full refund revokes access granted by that order only; partial refunds never revoke; progress and audit rows are kept. Admin refund initiation is optional and deferred to W4-O1 | FR-PAY-10, BR-21 | W3 |
| Q-06 | **Discount stacking.** How do instructor discount, promotion and coupon combine? | best single discount / stacked in order / coupon only | Instructor discount first, then one coupon; price never below 0 | FR-PAY-02..04, BR-06, BR-07 | W3 |
| Q-07 | **Onboarding.** How does someone become an Instructor? How is the first Admin created? | self-select at registration / admin approves / admin grants; seed admin by config | Self-select "apply as instructor", admin approves; Admin seeded at startup from configuration | FR-AUTH-07, FR-AUTH-08 | W1 |
| Q-08 | **Notifications.** Channel and triggers for the Observer Pattern. | in-app only / in-app + email (SMTP provider) | In-app first, email as `[PROP]`. Triggers: enrollment, lesson completion, course completion, certificate issued, approval decision, new Q&A answer, new announcement | FR-NOT-01/02 | W3 |
| Q-09 | **Stripe integration style.** | Stripe Checkout (hosted page) / Elements; webhook confirmation | **Decided (plan O4):** Stripe Checkout + signed, idempotent webhook; test mode only (ADR-0009 Accepted) | FR-PAY-01, FR-PAY-08, NFR-SEC-02 | W3 |
| Q-10 | **Hosted infrastructure.** Hosted DB and CDN SKU. | Azure SQL Database; Azure Front Door / Azure CDN Standard | Azure SQL (lowest tier); confirm current CDN SKU from Azure docs | FR-DEP-02, CON-08, CON-12 | W4 |
| Q-11 | **Tags.** What are tags for? | free labels on courses used for search/filter / curated by admin only | Admin-curated tags attached to courses, usable as search filter | FR-ADM-04 | W1 |
| Q-12 | **Platform settings.** Which settings exist? | proposed: commission %, currency, certificate title/signature text, approval required on/off, upload limits | Use the proposed list | FR-ADM-07 | W4 |
| Q-13 | **DB entity names.** Confirm A-09 against the PDF (names not recoverable from text). | confirm / correct | Please confirm | FR-AUTH-05/06, FR-COURSE-09 | W1 |
| Q-14 | **"Progress. js".** Which library is meant? | Progress.js (progressjs.com) / a typo for a generic progress bar | Treat as the Progress.js library for on-page progress indicators (e.g. upload/loading), plus a Bootstrap progress bar for course completion | FR-LRN-09, NFR-TECH-08 | W1 |
| Q-15 | **Editing a published course.** Does a change require re-approval? | no / yes for price and content / yes for any change | Re-approval only for adding or removing lessons; metadata edits apply immediately | BR-03 | W2 |
| Q-16 | **Deleting a course with enrollments.** | block / soft delete (hide, keep access for enrolled) | Soft delete; enrolled students keep access | FR-COURSE-05, BR-22 | W2 |
| Q-17 | **Auto-completion threshold.** At what point is a lesson "completed"? | video ended / ≥90% watched | ≥90% watched or ended | FR-LRN-02, BR-11 | W3 |
| Q-18 | **LinkedIn sharing.** Mechanism. | share-URL link (no API key) / "Add to Profile" certification URL | Add-to-Profile URL plus a share link to the public verification page | FR-CERT-05 | W4 |
| Q-19 | **Accessibility and localization.** | none / WCAG 2.2 AA target; English only | WCAG 2.2 AA as `[PROP]`; English only | NFR-USAB-02 | W1 |
| Q-20 | **Fill-in-the-blank matching.** | exact / case-insensitive trimmed / list of accepted answers | Case-insensitive, trimmed, list of accepted answers | FR-QUIZ-09 | W3 |
| Q-21 | **Preview lessons.** May non-enrolled users watch some lessons? | no / instructor marks free-preview lessons | Instructor-marked free preview (`[PROP]`) | BR-24, BR-25 | W2 |
| Q-22 | **Currency and tax.** | single currency (which?) / multi-currency; tax none | **Decided (plan D1):** single currency, no tax; `Commerce:Currency` (default USD), validated at startup and stored per order | A-06, FR-PAY-01 | W3 |
| Q-23 | **Upload limits.** | max file size, accepted formats | MP4/MOV/WEBM, max 2 GB per file (configurable) | FR-VID-06 | W2 |
| Q-24 | **iText licence.** iText 7+ is AGPL (or commercial). Is AGPL acceptable for an academic submission? | accept AGPL / buy commercial / pick another library | Accept AGPL for the academic scope and document it | NFR-LIC-01 | W4 |

Questions blocking Week 1: **Q-07, Q-11, Q-13, Q-14, Q-19**. Everything else can wait for its week, but earlier answers lower rework risk.
