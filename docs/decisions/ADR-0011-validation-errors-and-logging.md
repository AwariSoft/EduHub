# ADR-0011 — Validation, error handling and logging

- **Status:** Proposed
- **Requirements:** NFR-SEC-05, NFR-AVL-03

## Context
Input must be validated, errors must not leak internals, and production behaviour must be diagnosable.

## Decision
DataAnnotations for input shape in Web; business rules as explicit checks in Services throwing `NotFoundException`, `ForbiddenException`, `BusinessRuleException` and `ConflictException`; database constraints for integrity. One `ExceptionHandlingMiddleware` returns error pages for browsers and `ProblemDetails` for API calls. `ILogger<T>` with Application Insights in Azure; trace id in logs and error output; no secrets or SAS URLs in logs.

## Alternatives
- FluentValidation, Result types everywhere, Serilog: extra packages and style for few rules; rejected for simplicity.

## Consequences
- Small, consistent set of exception types. Expected outcomes (bad login, invalid coupon) are returned as values, not thrown.
