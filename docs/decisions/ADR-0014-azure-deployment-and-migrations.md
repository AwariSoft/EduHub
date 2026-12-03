# ADR-0014 — Azure deployment, CI/CD and database migrations

- **Status:** Proposed (OS, CDN SKU and hosted database pending AD-01, AD-08)
- **Requirements:** FR-DEP-01..06, NFR-DEPLOY-01..03, NFR-SEC-06

## Context
Azure App Service, Blob Storage and CDN are mandated. Database hosting and migration method are not.

## Decision
Single App Service (Basic or Standard, one instance), Azure SQL Database, one Storage account, CDN in front of Blob, Application Insights, managed identity where supported. GitHub Actions: build, unit and integration tests, publish with FFmpeg binaries, EF Core migrations bundle applied before deploy, health check after. Migrations are additive-first so a package rollback stays compatible. Development may auto-migrate; production never does at startup.

## Alternatives
- Auto-migrate at startup in production: races and permission needs.
- Containers on Container Apps or AKS: unnecessary for one app.
- Deployment slots: valuable but cost more; can be added later.

## Consequences
- Simple and cheap. The single instance is a deliberate limit (cache, worker).
