# ADR-0013 — Testing strategy

- **Status:** Proposed
- **Requirements:** NFR-MAINT-01, NFR-MAINT-02, NFR-ARCH-06, NFR-ARCH-07

## Context
Dependency injection is mandated for testability; layering rules need enforcement.

## Decision
Two test projects. `EduHub.UnitTests`: services against fakes, plus architecture rules (NetArchTest) and a DI container validation test. `EduHub.IntegrationTests`: EF Core on LocalDB, `WebApplicationFactory`, Azurite, signed Stripe webhook fixtures. Optional Playwright smoke test and k6 load scripts. xUnit throughout. Test names carry the `AC-FR-*` id they cover.

## Alternatives
- Testcontainers for SQL Server: heavier setup; LocalDB is already present.
- In-memory EF provider: hides relational behaviour (indexes, transactions).

## Consequences
- Integration tests depend on LocalDB being available on the developer and CI machine.
