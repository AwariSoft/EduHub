# ADR-0012 — In-memory caching and denormalized rating aggregates

- **Status:** Proposed
- **Requirements:** FR-DEP-05, NFR-PERF-01

## Context
Caching strategies are required. The deployment is one instance.

## Decision
`IMemoryCache` for the category tree, platform settings and short-lived catalog pages. `Course.AverageRating` and `ReviewCount` are columns updated in the review transaction. CDN and fingerprinted assets for static and media content.

## Alternatives
- Redis: needed only for several instances.
- Computing ratings per query: slower listing pages.

## Consequences
- Valid for a single App Service instance. A second instance requires a shared cache behind the same `ICacheService` seam.
