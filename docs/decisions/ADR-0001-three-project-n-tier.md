# ADR-0001 — Three-project N-Tier structure

- **Status:** Proposed
- **Requirements:** NFR-ARCH-01, NFR-ARCH-07

## Context
The PDF mandates `EduHub.Web`, `EduHub.Services` and `EduHub.Data`. Entities, Identity, blob storage and external-service adapters each need a home.

## Decision
Exactly three application projects. Entities, `AppDbContext`, repositories, `IUnitOfWork` and the blob storage adapter live in `EduHub.Data`. Business logic, DTOs, hosted workers and the Stripe, FFmpeg and iText adapters live in `EduHub.Services` behind interfaces. `Web` references `Services` only; an architecture test forbids Web code using `EduHub.Data` types. Two test projects: unit (with architecture rules) and integration.

## Alternatives
- Add `EduHub.Domain` and `EduHub.Infrastructure` (clean architecture): purer, but contradicts the mandated three layers and adds mapping and references.
- Put Stripe, FFmpeg and iText in `Data`: they are not data access.

## Consequences
- Fewer projects, simple references. Services holds third-party SDKs for payment, PDF and video, isolated behind interfaces.
- .NET project references are transitive, so the compiler cannot stop Web using Data types; the rule is enforced by a test.
