# Migration 002 review: `CatalogProfiles`

**Status:** generated, reviewed, **applied to `EduHub_Dev`** (approved by owner; applied together with migration 001 `InitIdentityAndProfiles`, which was pending at the time).
**Migration:** `src/EduHub.Data/Migrations/20261127193325_CatalogProfiles.cs` (+ `.Designer.cs`, updated `ApplicationDbContextModelSnapshot.cs`).
**Script:** `002-CatalogProfiles.sql` (idempotent, generated from migration 001 to 002).
**Tooling:** dotnet-ef 10.0.0, EF Core 10.0.0.

## Scope
Adds Category, Tag, CourseTag, Course, Section and Lesson (W1-06). Enums `CourseStatus` and `CourseLevel` are stored as `tinyint` with CHECK constraints.

## Decision: money precision
- `docs/plans/phase-1-foundation.md` W1-06 says `decimal(18,2)`.
- `docs/database/physical-model.md`, `logical-model.md`, `database/README.md` and the data dictionary say `DECIMAL(19,4)`.
- **Chosen: `DECIMAL(19,4)`.** Three database documents agree on it, and the plan line is the outlier. The database docs are the authoritative source for physical types.
- The plan wording should be corrected when the plan is next updated.

## Delete behaviour (physical-model §3)
- Only `CourseTag → Course` cascades (`FK_CourseTag_Course_CourseId ... ON DELETE CASCADE`).
- `Section → Course`, `Lesson → Section`, `Course → Category`, `Course → InstructorProfile`, `CourseTag → Tag`, `Category → Category` are all NoAction.
- Verified by `Course_With_Sections_Cannot_Be_Hard_Deleted` and `Deleting_A_Course_Cascades_Only_To_Its_Tags`.

## Constraints and indexes
- Check: `CK_Course_Price_Nonneg` (Price ≥ 0), `CK_Course_Status` (0..4), `CK_Course_Level` (0..2), `CK_Course_AverageRating` (0..5), `CK_Lesson_DurationSeconds` (≥ 1).
- Unique: `IX_Course_Code`, `IX_Course_Slug`, `IX_Category_Slug`, `IX_Tag_Name`.
- Non-unique: `IX_Course_CategoryId_Status_Level`, `IX_Course_Level_Status`, `IX_Category_ParentCategoryId`, `IX_Section_CourseId_OrderIndex`, `IX_Lesson_SectionId_OrderIndex`, and the FK index for `Course.InstructorProfileId`.
- `Course.RowVersion` is `rowversion`.

## Soft delete (BR-22)
- `Course` has `HasQueryFilter(!IsDeleted)`. `Section`, `Lesson` and `CourseTag` have matching filters through their Course, so a soft-deleted course hides its children too. EF reports no warnings for this model.

## Findings
- Two EF warnings (10622) appeared on the first draft because required children lacked the matching filter. Fixed before generating the migration.
- The partial unique index `(InstructorProfileId, IsDeleted) WHERE IsDeleted = 0` in physical-model §4 is **not** in this migration. It is an application rule, and EF Core `HasIndex(...).HasFilter(...)` needs SQL Server filter syntax. Tracked as an open item below.
- `Course.Code` and `Course.Slug` are both unique, as the data dictionary requires.

## Open items
- Partial unique index for one active course per instructor and title: not yet added (see Findings).
- `Course.Price` precision decision above needs owner sign-off.
