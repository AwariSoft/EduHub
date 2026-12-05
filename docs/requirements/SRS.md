# EduHub — Software Requirements Specification (SRS)

| | |
|---|---|
| Version | 0.1 (draft for approval) |
| Date | 2026-11-27 |
| Source of truth | `docs/source/EduHub_ProjectDetails.pdf` ("the PDF") |
| Scope | Four-week academic project (W1–W4), preserved as stated |
| Phase | Requirements only. No application code. |

Provenance tags used throughout the package: `[PDF]` stated in the PDF · `[INF]` inferred from necessary system behavior · `[PROP]` proposed improvement (never mandatory) · `[OPEN]` unresolved (see [assumptions-and-questions.md](assumptions-and-questions.md)).

## 1. Purpose

Define what EduHub must do and under what constraints, so that design and implementation can proceed without guessing.

## 2. Product overview `[PDF]`

EduHub is a Udemy-like e-learning platform. Instructors create and publish video courses organized into sections and lessons. Students enroll, watch videos, take quizzes, track progress and earn certificates. Paid courses use a payment gateway; certificates are generated automatically.

## 3. Scope

**In scope:** everything in the weekly sections of the PDF (see [traceability-matrix.md](traceability-matrix.md), section A, which indexes every PDF bullet).
**Out of scope:** anything not stated in the PDF and not marked `[INF]`. `[PROP]` items are optional and are not counted toward scope.
**Schedule:** four weeks. The PDF's weekly deliverables are the baseline (section 9).

## 4. Stakeholders and actors

| Actor | Description | Tag |
|---|---|---|
| Guest | Unauthenticated visitor; can browse and verify certificates | `[INF]` |
| Student | Enrolls, learns, takes quizzes, reviews | `[PDF]` |
| Instructor | Builds courses, answers students, sees revenue | `[PDF]` |
| Admin | Approves courses, manages users, categories, settings, reports | `[PDF]` |
| Stripe | External payment provider | `[PDF]` |
| Azure Blob / CDN | External media storage and delivery | `[PDF]` |
| Background worker | Internal: video processing, certificate generation | `[INF]` |

## 5. Mandated technology stack

No technology is substituted silently. Deviations are explicit.

| Technology (as written in PDF) | Status | Notes |
|---|---|---|
| ASP.NET Core MVC | Mandated `[PDF]` | Target **.NET 10 LTS** (approved, D-03) |
| Entity Framework Core | Mandated `[PDF]` | Provider: SQL Server `[INF]` (A-02) |
| ASP.NET Identity | Mandated `[PDF]` | |
| Azure Blob Storage | Mandated `[PDF]` | For videos and media |
| Stripe | Mandated `[PDF]` | Test mode assumed (A-05) |
| **iTextSharp** | **Approved substitution → iText 7+** | iTextSharp is deprecated/EOL (CON-02, D-02). AGPL licence note (NFR-LIC-01, Q-24) |
| Video.js | Mandated `[PDF]` | |
| "Progress. js" | Mandated `[PDF]`, meaning unclear | CON-03, Q-14 |
| Bootstrap 5 | Mandated `[PDF]` | |
| Microsoft Azure | Mandated `[PDF]` | App Service, Blob Storage, CDN named in W4 |
| Chart.js | Mandated `[PDF]` | W4 analytics |
| FFmpeg | Added (approved, D-04) | Video compression and thumbnails; PDF requires the capability but names no tool |
| SQL Server / Azure SQL | Added `[INF]`/`[OPEN]` | PDF names no database engine (CON-12, Q-10) |

## 6. Mandated design patterns `[PDF]`

| Pattern | Where it applies | Requirement |
|---|---|---|
| N-Tier Architecture | Solution structure: `EduHub.Web` (presentation), `EduHub.Services` (business logic), `EduHub.Data` (data access) | NFR-ARCH-01 |
| Repository | All data access in `EduHub.Data` | NFR-ARCH-02 |
| Unit of Work | Multi-entity transactions (e.g. checkout, enrollment + payment) | NFR-ARCH-03 |
| Strategy | Pricing, discounts, coupons | NFR-ARCH-04, FR-PAY-04 |
| Observer | Progress tracking and notifications | NFR-ARCH-05, FR-NOT-01 |
| Dependency Injection | All layers, for testability | NFR-ARCH-06 |

## 7. Domain entities

**Named in the PDF (W1), names reconstructed (A-09, Q-13):** Course, Section, Lesson, Category (with subcategories), InstructorProfile (with earnings), StudentProfile (with preferences), Enrollment, LessonProgress, Review.

**Required by `[PDF]` features but not listed (`[INF]`, CON-04):** Cart / CartItem, Order / OrderItem / Payment, Coupon, Promotion, Quiz / Question / AnswerOption / QuizAttempt, Note, Bookmark, QaThread / QaMessage, Announcement, Certificate, Tag / CourseTag, Notification, PlatformSetting, ReviewHelpfulVote, ApprovalDecision, Video (processing state).

## 8. Requirement documents

| Document | Contents |
|---|---|
| [functional-requirements.md](functional-requirements.md) | FR-* by area, each tagged and sourced |
| [non-functional-requirements.md](non-functional-requirements.md) | NFR-* architecture, technology, security, performance, documentation |
| [use-cases.md](use-cases.md) | UC-* with flows |
| [business-rules.md](business-rules.md) | BR-* |
| [role-permission-matrix.md](role-permission-matrix.md) | Role × capability |
| [acceptance-criteria.md](acceptance-criteria.md) | Given/When/Then per FR |
| [traceability-matrix.md](traceability-matrix.md) | PDF bullet → FR → NFR → UC → BR → AC |
| [assumptions-and-questions.md](assumptions-and-questions.md) | Decisions, inconsistencies, assumptions, open questions |

## 9. Four-week delivery map `[PDF]`

| Week | Theme | PDF deliverables | Main FR areas |
|---|---|---|---|
| W1 | Setup and course management | N-Tier implementation; database with Repository and Unit of Work; multi-role authentication; course browsing (filter, search, category navigation) | AUTH, CAT, COURSE (data model) |
| W2 | Instructor dashboard and content upload | Instructor dashboard; video upload to Azure Blob; interactive course builder; content management | COURSE, BLD, VID, QA, ANN |
| W3 | Student experience and payments | Learning experience with progress; Stripe payments; quiz system; reviews | LRN, ENR, CART, PAY, QUIZ, REV, NOT |
| W4 | Certificates, admin, deployment | Automated certificates; admin dashboard; analytics; Azure deployment with documentation; full project documentation | CERT, ADM, ANL, DEP |

**`[PROP]` build-order tiers (no scope removed).** If time runs short, finish in this order: Tier 1 W1 foundation, course CRUD, video upload and playback, enrollment, progress, Stripe. Tier 2 quizzes, reviews, certificates, admin approval. Tier 3 analytics charts, bulk upload, notes and bookmarks, LinkedIn sharing, performance tuning. The PDF itself orders by week; tiers only guide triage.

## 10. Key inconsistencies

Full register in [assumptions-and-questions.md](assumptions-and-questions.md) section 2. The two called out by the product owner:

1. **Immediate publishing vs administrative approval (CON-01).** Resolved: approval is required; "publish" means "submit for review". Courses are visible only after admin approval.
2. **Deprecated iTextSharp (CON-02).** Resolved: iText 7+ as an approved substitution, with the AGPL licence implication recorded.

## 11. Open decisions requiring approval

See [assumptions-and-questions.md](assumptions-and-questions.md) section 4 (Q-01 to Q-24). Blocking Week 1: Q-07, Q-11, Q-13, Q-14, Q-19.

## 12. Known limitation of this document

The PDF text was extracted with `pdftotext`. The Week-1 database table names did not survive extraction (CON-17); they are reconstructed from their descriptions and need confirmation.
