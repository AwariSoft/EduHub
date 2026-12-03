# ADR-0004 — ASP.NET Identity, cookies, two-level authorization

- **Status:** Proposed
- **Requirements:** FR-AUTH-01..08, NFR-SEC-03, NFR-SEC-04

## Context
Three roles; instructors and students must be limited to their own resources; the Web layer must not use Data types, but `ApplicationUser` is an EF/Identity entity.

## Decision
- Identity with `IdentityUser<int>` in `EduHub.Data`; cookie authentication; one role per user.
- `Web` uses `[Authorize(Roles=…)]` for coarse gating. Services enforce resource ownership using `ICurrentUser`.
- `IAccountService` in Services wraps `UserManager` and `SignInManager`; Web never touches them.
- Instructor onboarding by application plus admin approval; first Admin seeded from configuration (both proposed, Q-07).

## Alternatives
- JWT: no API consumer needs it.
- Allow Web to use Identity types directly: simpler, but breaks the "Web does not use Data" rule and spreads user logic into controllers.
- Policy-based resource handlers: need the entity loaded twice or an extra query.

## Consequences
- Authentication code is testable in Services. Services takes an ASP.NET Core framework reference.
- Ownership checks must be written in every service method touching owned data; covered by unit tests and a review checklist.
