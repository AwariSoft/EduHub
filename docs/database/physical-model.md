# EduHub — Physical Data Model (SQL Server / EF Core)

SQL Server specifics and EF Core mapping notes. The logical model in `logical-model.md` is the authoritative entity list; this document adds physical types, defaults, constraints, EF configuration, and the FK delete-behavior matrix.

## 1. Data Types

| Logical type | SQL Server type | EF Core property |
|---|---|---|
| Integer identity key | `INT IDENTITY(1,1)` | `int` `[Key]` |
| Boolean | `BIT NOT NULL` | `bool` |
| UTC timestamp | `DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME()` | `DateTime` (shadow, set via `IClock`) |
| Money | `DECIMAL(19,4) NOT NULL` | `decimal` |
| Short string (code/slug) | `NVARCHAR(64) NOT NULL` | `string` |
| Medium string | `NVARCHAR(256) NOT NULL` | `string` |
| Long text | `NVARCHAR(MAX)` | `string` |
| Enum (status, type) | `TINYINT NOT NULL` + CHECK | `byte` (enum mapped to byte) |
| RowVersion | `ROWVERSION` (timestamp) | `byte[]` `[Timestamp]` |
| JSON / blob | `NVARCHAR(MAX)` (serialized) | `string` |

All timestamps use `IClock` in code; migrations set column default `SYSUTCDATETIME()`.

## 2. Table-Level EF Core Configuration (summary)

```csharp
// Entity type builder pattern (in EduHub.Data/Configurations)
entity.ToTable("Course");                   // schema = dbo
entity.HasKey(e => e.CourseId);
entity.Property(e => e.CourseId).UseIdentityColumn();
entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
entity.Property(e => e.UpdatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
entity.Property(e => e.RowVersion).IsRowVersion();
entity.HasIndex(e => e.Slug).IsUnique();
entity.HasIndex(e => new { e.CategoryId, e.Status, e.Level });
entity.HasCheckConstraint("CK_Course_Price_Nonneg", "Price >= 0");
entity.HasCheckConstraint("CK_Course_Status", "Status IN (0,1,2,3,4)");
entity.HasCheckConstraint("CK_Course_Level", "Level IN (0,1,2)");
entity.HasOne(e => e.InstructorProfile)
      .WithMany(p => p.Courses)
      .HasForeignKey(e => e.InstructorProfileId)
      .OnDelete(DeleteBehavior.NoAction);
entity.HasOne(e => e.Category)
      .WithMany(c => c.Courses)
      .HasForeignKey(e => e.CategoryId)
      .OnDelete(DeleteBehavior.NoAction);
entity.HasQueryFilter(e => !e.IsDeleted);   // soft-delete filter
```

Repeat for each entity; key differences noted in §3.

## 3. FK Delete-Behavior Matrix

| Child → Parent | Behavior | Rationale |
|---|---|---|
| AspNetUserRoles → AspNetUsers | `Cascade` | Identity standard |
| AspNetUserRoles → AspNetRoles | `Cascade` | Identity standard |
| StudentProfile → AspNetUsers | `Cascade` | Profile dies with user |
| InstructorProfile → AspNetUsers | `Cascade` | Profile dies with user |
| CourseTag → Course | `Cascade` | Tags removed with course |
| CourseTag → Tag | `NoAction` | Tag shared; delete blocked |
| Section → Course | `NoAction` | Soft-delete course instead (BR-22) |
| Lesson → Section | `NoAction` | Same |
| VideoAsset → Lesson | `Cascade` | Blob cleanup by worker |
| Enrollment → StudentProfile | `NoAction` | History preserved |
| Enrollment → Course | `NoAction` | Soft-delete course instead |
| LessonProgress → Enrollment | `Cascade` | Orphan progress meaningless |
| LessonProgress → Lesson | `NoAction` | Lesson referenced; soft-delete parent if needed |
| Note/Bookmark → StudentProfile | `NoAction` | Student deletes own notes |
| Note/Bookmark → Lesson | `NoAction` | Lesson referenced |
| CartItem → Cart | `Cascade` | Cart cleared = items cleared |
| CartItem → Course | `NoAction` | Course survives |
| OrderItem → Order | `NoAction` | Order immutable |
| OrderItem → Course | `NoAction` | Course soft-deleted; history kept |
| Order → Payment | `NoAction` | Payment immutable |
| Order → StripeEvent | `NoAction` | StripeEvent immutable |
| Payment → Order | `NoAction` | Same |
| QuizAttempt → StudentProfile | `NoAction` | Attempts preserved |
| QuizAttempt → Quiz | `NoAction` | Quiz referenced |
| AttemptAnswer → QuizAttempt | `Cascade` | Answer lives with attempt |
| AttemptAnswer → AnswerOption | `NoAction` | AnswerOption referenced |
| Review → StudentProfile | `NoAction` | Review preserved |
| Review → Course | `NoAction` | Course soft-deleted |
| ReviewHelpfulVote → Review | `Cascade` | Vote removed with review |
| ReviewHelpfulVote → AspNetUsers | `NoAction` | User survives |
| QaQuestion → Course | `NoAction` | Course soft-deleted |
| QaQuestion → StudentProfile | `NoAction` | Question preserved |
| QaAnswer → QaQuestion | `Cascade` | Answer with question |
| QaAnswer → StudentProfile | `NoAction` | Answer preserved |
| Announcement → Course | `NoAction` | Course soft-deleted |
| Certificate → Enrollment | `NoAction` | Certificate is earned artifact |
| ApprovalDecision → Course | `NoAction` | Audit preserved |
| ApprovalDecision → AspNetUsers (Admin) | `NoAction` | Admin survives |
| Notification → StudentProfile | `NoAction` | Notifications preserved |
| Notification → Course | `NoAction` | Course soft-deleted |
| Notification → AspNetUsers (Related) | `NoAction` | User survives |

**No other `Cascade` paths.** The only `Cascade` deletes are from aggregate roots where the children have no independent meaning: `CartItem` (owned by `Cart`), `LessonProgress` (owned by `Enrollment`), `AttemptAnswer` (owned by `QuizAttempt`), `ReviewHelpfulVote` (owned by `Review`), `QaAnswer` (owned by `QaQuestion`), and Identity standard cascades.

## 4. Unique Constraints (physical)

- `AspNetUsers.NormalizedUserName` — unique, filtered.
- `AspNetUsers.NormalizedEmail` — unique, filtered (Identity config).
- `Category.Slug` — unique.
- `Tag.Name` — unique.
- `Course.Code` — unique human-readable code (e.g. "C101").
- `Course.Slug` — unique URL slug.
- `Course` partial unique index on `(InstructorProfileId, IsDeleted) WHERE IsDeleted = 0` — one active draft per instructor per title (application rule).
- `Enrollment (StudentId, CourseId)` — unique, blocks duplicates (FR-ENR-02).
- `Cart (UserId)` — one cart per user.
- `CartItem (CartId, CourseId)` — one line per course in cart.
- `Coupon.Code` — unique code.
- `Order.ReceiptNumber` — unique receipt number.
- `Payment.TransactionId` — unique.
- `Payment.StripePaymentIntentId` — unique.
- `StripeEvent.EventId` — unique idempotency key (FR-PAY-08).
- `Review (StudentId, CourseId)` — one review per student per course.
- `ReviewHelpfulVote (ReviewId, UserId)` — one vote per user per review.
- `Certificate.Code` — unique verification code.
- `Certificate.EnrollmentId` — one certificate per enrollment.
- `PlatformSetting.Key` — unique config key.

## 5. Check Constraints (physical)

Every enum column has a `CHECK` constraint listing its allowed values per the enum tables in `logical-model.md` §6. Every money column has `CHECK (col >= 0)`.

```sql
-- Example for Course.Status
ALTER TABLE [Course] WITH CHECK ADD CONSTRAINT [CK_Course_Status]
  CHECK ([Status] IN (0,1,2,3,4));
```

## 6. Indexing (covered fully in `indexing-strategy.md`)

Clustered index = PK. Non-clustered indexes per query pattern; all indexes include `INCLUDE` columns to avoid key lookups. Fill factor 90% on write-heavy tables (Order, Enrollment, LessonProgress).

## 7. EF Core Migration Conventions

- **Naming:** `YYYYMMDDHHMMSS_Description` (EF Core default). Migration bundle generated per ADR-0014.
- **Schema:** `dbo` only.
- **Seeding:** Static seed data (admin user, root categories, sample courses for W1 browsing FR-CAT-09) in a dedicated migration using `HasData()`; no application startup seeding.
- **Additive-first:** New columns default to nullable or have server defaults; no `DROP COLUMN` or `ALTER COLUMN` that requires table rebuild until a later expand/contract cycle.
- **Concurrency tokens:** `RowVersion` mapped via `.IsRowVersion()` on Course, Order, Coupon.
- **Shadow properties:** `CreatedAt`, `UpdatedAt` on all entities; configured in base `EntityTypeConfiguration`.
- **Query filters:** `IsDeleted` on Course via `.HasQueryFilter(e => !e.IsDeleted)`.

## 8. Filegroup / Storage (optional, future)

All tables on `PRIMARY` for the academic delivery. If growth demands, move `LessonProgress`, `StripeEvent`, `Notification`, `AttemptAnswer` to a separate filegroup with its own disk.

## 9. Security

- `db_owner` for migration runner (CI only).
- App connects as contained database user with `db_datareader`, `db_datawriter`, EXEC on stored procs (none planned).
- No `TRUSTWORTHY`, no CLR, no cross-database ownership chaining.