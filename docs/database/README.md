# EduHub — Database Design

Status: **Proposed, awaiting approval.** Documents the MSSQL relational model for EduHub; no application code and no database creation. Implements `docs/requirements/` (123 FRs) and `docs/architecture/` (14 ADRs).

Approved schema decisions:
- `COURSE.InstructorProfileId` FK (not `UserId`).
- `ORDERITEM.CourseId` real FK with `NO ACTION`; courses soft-delete (BR-22).
- Enumerations are `tinyint` + `CHECK`.
- Money is `DECIMAL(19,4)`; single currency in `PLATFORMSETTING` (Q-22).

## Documents

| File | Contents |
|---|---|
| [ERD.md](ERD.md) | Mermaid ERD in 5 subject-area blocks; table inventory (45 tables) |
| [logical-model.md](logical-model.md) | Entities, attributes, 3NF rationale, denormalizations, conventions, enum values |
| [physical-model.md](physical-model.md) | SQL Server types, EF Core config, FK delete matrix, unique/check constraints, migrations |
| [data-dictionary.md](data-dictionary.md) | Per-table columns, types, nullability, defaults, PK/FK/unique/check/indexes/delete/concurrency |
| [indexing-strategy.md](indexing-strategy.md) | Per-table indexes with query patterns and write-cost trade-offs |
| [migration-strategy.md](migration-strategy.md) | EF Core migration workflow, additive-first, seeding, rollback |

## Verification Checklist (post-write)

1. Every file exists on disk and is non-empty.
2. Every table in `data-dictionary.md` appears in `ERD.md` and this README.
3. Every FK referenced in `data-dictionary.md` matches the delete matrix in `physical-model.md`.
4. Every money column is `DECIMAL(19,4)`; every timestamp is `DATETIME2(3)`.
5. No `CASCADE` on financial/enrollment FKs (only CartItem→Cart, LessonProgress→Enrollment, and aggregate-root children).
6. `git status` shows only `docs/database/` added.

Open dependencies (recorded): Q-01, Q-04, Q-05, Q-06, Q-09, Q-13, Q-22, Q-24.