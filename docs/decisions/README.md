# Architecture Decision Records

All records are **Proposed** until approved. They explain the choices in [../architecture/](../architecture/README.md). Open decisions that need approval are listed there as AD-01 to AD-12.

| ADR | Title | Pattern or topic | Open item |
|---|---|---|---|
| [0001](ADR-0001-three-project-n-tier.md) | Three-project N-Tier structure | N-Tier | AD-07 |
| [0002](ADR-0002-modular-monolith-mvc.md) | Single deployable, server-rendered MVC | style | — |
| [0003](ADR-0003-repository-and-unit-of-work.md) | Thin Repository and Unit of Work over EF Core | Repository, Unit of Work | — |
| [0004](ADR-0004-identity-cookie-auth-and-authorization.md) | Identity, cookies, two-level authorization | Dependency Injection seams | AD-04 |
| [0005](ADR-0005-strategy-for-pricing-and-grading.md) | Strategy for pricing and grading | Strategy | Q-06 |
| [0006](ADR-0006-observer-via-in-process-events.md) | Observer as in-process domain events | Observer | — |
| [0007](ADR-0007-direct-blob-upload-and-db-backed-ffmpeg-worker.md) | Direct-to-Blob upload, database-backed FFmpeg worker | video | AD-01, AD-03, AD-05 |
| [0008](ADR-0008-progressive-mp4-streaming-with-bucketed-sas.md) | Progressive MP4 with time-bucketed SAS via CDN | video security | AD-02 |
| [0009](ADR-0009-stripe-checkout-and-idempotent-webhook.md) | Stripe Checkout and idempotent webhook | payments | Q-09 |
| [0010](ADR-0010-certificate-snapshot-and-on-demand-pdf.md) | Certificate snapshot, on-demand iText 7+ PDF | certificates | AD-06, Q-24 |
| [0011](ADR-0011-validation-errors-and-logging.md) | Validation, errors, logging | cross-cutting | — |
| [0012](ADR-0012-caching-and-denormalized-aggregates.md) | In-memory cache, denormalized ratings | performance | — |
| [0013](ADR-0013-testing-strategy.md) | Testing strategy | quality | AD-11 |
| [0014](ADR-0014-azure-deployment-and-migrations.md) | Azure deployment, CI/CD, migrations | deployment | AD-01, AD-08 |

Already approved in earlier work and referenced here: D-01 course approval required, D-02 iText 7+ replaces iTextSharp, D-03 .NET 10 LTS, D-04 FFmpeg video pipeline (see `docs/requirements/assumptions-and-questions.md`).

## Format
Each ADR has: Status, Requirements, Context, Decision, Alternatives, Consequences. Change a decision by adding a new ADR that supersedes the old one; do not edit an approved ADR in place.
