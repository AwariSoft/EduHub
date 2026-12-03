# ADR-0003 — Thin Repository and Unit of Work over EF Core

- **Status:** Proposed
- **Requirements:** NFR-ARCH-02, NFR-ARCH-03

## Context
Both patterns are mandated. EF Core's `DbContext` already implements both in spirit.

## Decision
`IRepository<T>` for basic operations, plus named repositories (`ICourseRepository`, `IEnrollmentRepository`, `IOrderRepository`, `IReportRepository`) where queries need names. Repositories return entities or projections, never `IQueryable`. `IUnitOfWork` exposes repositories, `SaveChangesAsync` and `ExecuteInTransactionAsync`. One scoped instance per request or job over one `AppDbContext`. Services own transaction boundaries. Read-only queries use `AsNoTracking`.

## Alternatives
- Use `DbContext` directly in services: simpler, but violates the mandate and makes unit tests need a database.
- Generic repository only: pushes query logic into services.

## Consequences
- Services are unit-testable with fakes. Queries live in one layer.
- Some wrapper code that mostly forwards to EF; kept deliberately small.
