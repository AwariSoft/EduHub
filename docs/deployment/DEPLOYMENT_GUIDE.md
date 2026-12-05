# EduHub Azure deployment preparation

Prepared 2 December 2026. Targets are proposed for staged verification. Provisioning and deployment have not been executed.

## Topology and estimated cost

Start with a single Linux Azure App Service, Azure SQL Database, private GPv2 Blob containers, Application Insights and Key Vault. Use Azure Front Door Standard for public static assets and HTTPS traffic. Keep private playback, identity, verification and Stripe webhook paths uncached. The current student player uses private Blob SAS and supports byte ranges.

| Resource | Illustrative charge or billing dimension |
| --- | --- |
| App Service Linux B1 | Public list price USD 13.14 per month for one instance. Use a slot-capable plan if staging slot swaps are required. [App Service plans and rates](https://azure.microsoft.com/en-us/pricing/details/app-service/linux/) |
| Azure SQL Database | An eligible free serverless database includes 100,000 vCore seconds and 32 GB of data and backup storage per month. Confirm the subscription and overage setting. [SQL free offer](https://learn.microsoft.com/azure/azure-sql/database/free-tier) |
| Azure Front Door Standard | Base USD 35 per month plus requests and transfer. The public Middle East and Africa first-tier client transfer rate is USD 0.11 per GB. [Front Door rates](https://azure.microsoft.com/en-us/pricing/details/frontdoor/) |
| Blob Storage, monitoring and Key Vault | Estimate Hot LRS stored GiB, transactions and transfer, log ingestion and retention, and vault transactions. [Blob rates](https://azure.microsoft.com/en-us/pricing/details/storage/blobs/) |

The illustrative app and edge base is USD 48.14/month with an eligible free SQL database, before usage, taxes or a higher App Service tier. For example, 100 GB of billed Zone 7 Front Door transfer adds about USD 11 before request, SQL, Blob and monitoring charges. Confirm region, .NET 10 runtime, SKU availability, quotas and subscription-specific rates in the Azure portal and [pricing calculator](https://azure.microsoft.com/en-us/pricing/calculator/) before resource approval. No subscription-specific quote or quota validation was performed.

## Package and workflow

Run `dotnet restore EduHub.slnx`, `dotnet test -c Release -m:1` on a Windows runner with LocalDB, then `dotnet publish src/EduHub.Web -c Release --no-restore -o publish`. The GitHub workflow restores, builds, exercises the unit and architecture tests, and archives the publish output. Run the LocalDB integration suite and the browser checklist separately as release gates. The workflow has read-only repository permissions and contains no cloud deploy step.

Use the framework-dependent package with the App Service .NET 10 runtime. Deploy a staging copy of the package after database staging checks. Verify SkiaSharp native loading, persistent storage, and FFmpeg prerequisites before enabling hosted media ingestion. Archive the exact package and migration SQL by commit SHA.

## Configuration and secret management

Start from [the production configuration example](appsettings.Production.example.json). Translate JSON keys into App Service settings using double underscores for nested keys, or merge the checked sample into deployment configuration. Replace the example hostname, SMTP server and storage paths.

- Set `ASPNETCORE_ENVIRONMENT=Production`, `AllowedHosts` to the approved origin hostnames and HTTPS-only on App Service. Validate Front Door host forwarding. Restrict the App Service origin to approved traffic.
- Supply `ConnectionStrings__DefaultConnection` as a Key Vault-backed app setting or use a supported Microsoft Entra SQL connection with a separately provisioned principal. Give the app runtime DML access and use a separate deployment principal for schema changes.
- Store Stripe API, webhook and SMTP credentials in Key Vault. Use test mode in staging. Keep checkout and certificate public origins aligned with the public HTTPS hostname.
- Keep Blob containers private. Provision and verify storage data permissions for the chosen credential. The current binary accepts a Key Vault-backed `Media__ConnectionString`. `Media__AccountUri` uses the app system-assigned managed identity. Assign private-container data permissions and account-level permission to obtain user delegation keys.
- Keep thumbnail storage outside the web root and preserve it when replacing release files. Confirm persistent Data Protection keys so sessions survive restarts and deployments.
- Disable both startup schema changes and seeding in deployed environments. Bootstrap initial Admin access through the approved seeding procedure in a one-time controlled maintenance session.

## Schema, backups and rollback

1. Capture the staging or production migration history and the currently deployed commit. Schedule the change and establish a rollback owner.
2. Generate incremental review SQL with `dotnet ef migrations script <previous> <target> --project src/EduHub.Data --startup-project src/EduHub.Web`. Inspect for destructive changes and test the exact SQL against a restored staging database.
3. Verify a recent recoverable Azure SQL point-in-time restore and record the restore target and retention. Enable Blob recovery protections suitable for the content retention requirements and verify the thumbnail backup separately.
4. Apply with a DDL principal and fail-on-error. Confirm the target migration appears once. Deploy the staged package only after the schema check.
5. If application validation fails, restore the last known good package or switch the slot back after confirming schema compatibility. Reconcile financial activity before any database recovery. Prefer a forward fix for an additive migration. Restore into a separate database, validate row counts and transactions, and obtain explicit approval before cutover.

## Health and traffic verification

Use `/health` for liveness and `/health/ready` for SQL connectivity. Neither substitutes for a transaction smoke test. Configure Application Insights request and dependency monitoring, a health alert, an exception/error-rate alert and cost budgets. Strip secrets and SAS query strings from logs. Restrict access to operational logs and configure retention.

In staging, verify startup and schema, test sign-in and email, load a published course, check authorization denial, play a private video, complete a quiz, download and verify a certificate, test Stripe checkout and refund in sandbox, and compare report totals. Keep private asset, account and payment endpoints excluded from edge caching. Use the [manual acceptance checklist](../testing/manual-acceptance-checklist.md).

## Remaining staging gates

- Confirm cloud region, runtime, domain, secrets, Azure access and budgets.
- Resolve trusted account-email origin handling, hosted Instructor media ingestion/preview, managed identity validation and durable thumbnail/Data Protection storage before production release.
- Verify the approved iText license for deployment, test non-Latin certificate output and run the hosted smoke and restore drills.
- The local release evidence and gaps are recorded in [PROJECT_STATUS.md](../PROJECT_STATUS.md), the [security audit](../testing/security-audit.md) and [system test report](../testing/test-report.md).
