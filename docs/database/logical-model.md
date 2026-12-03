# EduHub — Logical Data Model

## 1. Purpose & Scope

This document describes the **logical** structure of the EduHub database: entities, attributes, relationships, and the business rules that the model must enforce. It is technology-agnostic; physical types and SQL Server specifics live in `physical-model.md`, column-level detail in `data-dictionary.md`.

Source: `docs/requirements/` (SRS, FRs, BRs) and `docs/architecture/` (ADRs). Approved schema decisions applied throughout:

- `COURSE.InstructorProfileId` is the ownership FK (not `UserId`).
- `ORDERITEM.CourseId` is a real FK with `NO ACTION`; courses soft-delete (BR-22).
- Enumerations are `tinyint` + `CHECK`.
- Money is `DECIMAL(19,4)`; single currency in `PLATFORMSETTING` (Q-22).

## 2. Normalization

The model is in **third normal form (3NF)** with two deliberate, documented denormalizations:

| Denormalization | Location | Justification | Source |
|---|---|---|---|
| `COURSE.AverageRating`, `COURSE.ReviewCount` | COURSE | Listing pages avoid an aggregate over REVIEW on every read; updated in the same transaction as the review change. | ADR-0012 |
| Price/commission snapshots | ORDERITEM (`ListPrice`, `DiscountApplied`, `PricePaid`, `CommissionPercent`, `InstructorEarning`) | Reports and instructor earnings must not change when course price or platform commission changes later. | BR-20, ADR-0012 |

No other denormalization is permitted without an ADR.

## 3. Entity Groups

### 3.1 Identity & Profiles
- **AspNetUsers / AspNetRoles / AspNetUserRoles** — standard ASP.NET Core Identity (int keys). A user holds one role (A-15, BR-29).
- **StudentProfile** — 1:0..1 with AspNetUsers; preferences.
- **InstructorProfile** — 1:0..1 with AspNetUsers; bio, earnings total.

### 3.2 Catalog
- **Category** — self-referencing (parent/child) for subcategories.
- **Tag / CourseTag** — many-to-many Tag↔Course.
- **Course** — title, description, price, level, thumbnail, status, `InstructorProfileId` FK, denormalized rating columns, `IsDeleted`, `RowVersion`.
- **Section** — belongs to Course, ordered.
- **Lesson** — belongs to Section, video URL + duration.
- **VideoAsset** — 1:0..1 with Lesson; processing state machine.
- **Promotion** — platform or instructor promotion rows.

### 3.3 Learning
- **Enrollment** — unique `(StudentId, CourseId)`; status, `CompletedAt`.
- **LessonProgress** — per (Enrollment, Lesson); max position, watched seconds, completed flag.
- **Note** — per (Student, Lesson) with timestamp.
- **Bookmark** — per (Student, Lesson).

### 3.4 Commerce
- **Cart / CartItem** — per-user cart; rejects owned/duplicate courses (FR-CART-03).
- **Coupon** — code, validity, usage limits, scope.
- **Order / OrderItem** — order header + line snapshots; `RowVersion` on Order.
- **Payment** — provider reference per order.
- **StripeEvent** — unique `EventId` for webhook idempotency.

### 3.5 Quizzes
- **Quiz** — per Course or Section; passing score.
- **Question / AnswerOption** — three question types share AnswerOption.
- **QuizAttempt / AttemptAnswer** — immutable attempt history.

### 3.6 Social
- **Review** — unique `(StudentId, CourseId)`; 1–5 stars + text.
- **ReviewHelpfulVote** — unique `(ReviewId, UserId)`.
- **QaQuestion / QaAnswer** — course Q&A.
- **Announcement** — per course.

### 3.7 Certificates & Admin
- **Certificate** — unique `EnrollmentId` and unique `Code`; snapshot fields.
- **ApprovalDecision** — audit of course approval.
- **PlatformSetting** — key/value config (commission %, currency, etc.).
- **Notification** — per-user in-app notifications.

## 4. Ownership Model

Every owned resource carries an explicit ownership column so the Services layer can enforce ownership without inferring it (ADR-0004, NFR-SEC-04):

| Resource | Owner column |
|---|---|
| Course, Section, Lesson, VideoAsset, Quiz, Announcement | `Course.InstructorProfileId` (via parent) |
| Enrollment, LessonProgress, Note, Bookmark, Cart, Order, QuizAttempt, Review, Certificate | `StudentId` / `UserId` |
| ReviewHelpfulVote | `UserId` |
| QaQuestion | `StudentId` (author) |
| ApprovalDecision, PlatformSetting | Admin only (no owner column) |

## 5. Conventions

- **Keys:** integer identity (`int`) primary keys; `AspNet*` use Identity's configured key type.
- **Timestamps:** every table has `CreatedAt` and `UpdatedAt` as `DATETIME2(3)` UTC, set through `IClock` (never `GETDATE()` in app code).
- **Money:** `DECIMAL(19,4)`; never negative (CHECK).
- **Enums:** `tinyint` + CHECK constraint; value tables in §6.
- **Concurrency:** `RowVersion` on COURSE, ORDER, COUPON.
- **Soft delete:** `IsDeleted` on COURSE only (BR-22); all other deletes are hard or restricted.

## 6. Enumeration Value Tables

| Enum | Values |
|---|---|
| CourseStatus | 0 Draft, 1 PendingApproval, 2 Published, 3 Rejected, 4 Unpublished |
| VideoAssetStatus | 0 AwaitingUpload, 1 Uploaded, 2 Processing, 3 Ready, 4 Failed, 5 Abandoned |
| OrderStatus | 0 Pending, 1 Paid, 2 Expired, 3 Refunded |
| EnrollmentStatus | 0 Active, 1 Completed, 2 Cancelled |
| QuestionType | 0 MultipleChoice, 1 TrueFalse, 2 FillInBlank |
| CouponScope | 0 SiteWide, 1 PerCourse |
| NotificationType | 0 Enrollment, 1 LessonCompleted, 2 CourseCompleted, 3 CertificateIssued, 4 Approval, 5 QaAnswer, 6 Announcement |
| ApprovalOutcome | 0 Approved, 1 Rejected |

## 7. Invariants Enforced by the Model

1. No duplicate enrollment — unique `(StudentId, CourseId)`.
2. No duplicate certificate — unique `EnrollmentId` + unique `Code`.
3. Payment idempotency — unique `StripeEvent.EventId`; enrollment unique; one transaction (Unit of Work) covers StripeEvent + Order + Enrollment + Cart.
4. One review per student per course; one helpful vote per user per review.
5. Money never below 0.
6. Course soft-delete preserves order history (BR-22).
7. Ownership columns present on every owned resource.

## 8. Open Dependencies (recorded, not re-decided)

Q-01 completion rule, Q-04 commission, Q-05 refunds, Q-06 discount stacking, Q-09 Stripe style, Q-13 entity-name confirmation, Q-22 currency, Q-24 iText licence. The schema assumes the proposed answer for each; each is isolated so a different answer is a small change.