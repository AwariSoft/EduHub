# Requirements coverage at the Release checkpoint

The mappings refer to the original requirements under [requirements](../requirements/) and the latest test evidence in [test-report.md](test-report.md). Earlier integrations use the evidence linked from [PROJECT_STATUS.md](../PROJECT_STATUS.md).

| Scope | Verification | Remaining coverage |
| --- | --- | --- |
| Identity, role separation and ownership | HTTP integration tests and cross-role browser logins | Production email delivery, proxy host allowlist and external identity configuration |
| Catalog, enrollment and commerce | SQL Server HTTP integration for free and paid paths, Stripe signature and reconciliation tests, recorded Stripe test-mode walkthrough | Repeat checkout and Dashboard refund in the production-like staging environment |
| Instructor builder and administration | Real SQL and browser workflow for submit, reject, revise, resubmit, approve and visibility. Browser account status toggling | Concurrent curriculum writes during submission, production media ingestion, full category/tag lifecycle |
| Learning, quizzes and certificates | Browser playback, saves and PDF; HTTP integration on eligibility, attempts, answers and verification | Playback assurance decision, international PDF font rendering and real LinkedIn account submission |
| Reviews | Browser review and moderation, SQL uniqueness and markup escaping | Broader keyboard-only and screen-reader pass |
| Sales, refunds and course analytics | Multi-currency deterministic fixture, dashboard Chart.js and downloaded UTC CSV | High-volume query plans, production traffic and large CSV resource use |
| Deployment | Use the staging checklist and deployment guide when the Azure environment is approved | Hosted integration, backup restore drill and smoke verification |

See [security-audit.md](security-audit.md) for control gaps and required regression tests.
