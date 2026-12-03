# ADR-0002 — Single deployable, server-rendered MVC

- **Status:** Proposed
- **Requirements:** NFR-TECH-01, NFR-TECH-09, NFR-SCOPE-01

## Context
Four-week scope, one team, ASP.NET Core MVC and Bootstrap 5 mandated.

## Decision
One ASP.NET Core MVC application, Razor views, Bootstrap 5, small amounts of plain JavaScript (Video.js, Chart.js, SortableJS, Progress.js). JSON endpoints only where a page needs them (progress heartbeat, stream URL, notifications, charts, reorder). Background workers run in the same process as hosted services.

## Alternatives
- SPA plus API: doubles the UI work, not asked for.
- Microservices or a separate worker host: more infrastructure for no stated need.

## Consequences
- Simplest deployment (one App Service). Workers share CPU with the web app on one instance.
- Scaling out later needs a shared cache and care with the polling worker (see ADR-0007, ADR-0012).
