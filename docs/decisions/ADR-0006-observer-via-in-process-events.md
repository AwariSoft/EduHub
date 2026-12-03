# ADR-0006 — Observer pattern as in-process domain events

- **Status:** Proposed
- **Requirements:** FR-LRN-08, FR-NOT-01, NFR-ARCH-05

## Context
Progress changes must trigger completion checks, certificate issuance and notifications.

## Decision
`IEventPublisher` plus `IEventObserver<TEvent>`; observers are discovered through DI. Services publish **after** committing. Dispatch is synchronous and sequential within the request; the publisher logs and swallows observer failures. Certificate issuance is idempotent and re-checked when the student opens the course or certificates page.

## Alternatives
- `IObservable<T>` / Rx: unneeded complexity.
- Outbox table with a dispatcher: durable, but more code and a polling job; deferred.
- Message broker (Service Bus): infrastructure and cost for no stated need.

## Consequences
- Easy to add an observer without touching the subject.
- Events are not durable: a crash between commit and dispatch can drop a notification; the certificate case is repaired on read. Upgrade path: outbox table.
