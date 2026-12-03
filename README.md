# EduHub

EduHub is a course marketplace and learning management application. Students enroll or buy courses, watch private lessons, take quizzes and earn verifiable certificates. Instructors submit courses for approval. Administrators manage publication, user access and payment records.

## Run locally

Use Windows with the .NET 10 SDK, SQL Server LocalDB, and the ASP.NET Core HTTPS development certificate. Azurite and FFmpeg/ffprobe are required for local media authoring. The default development email transport is SMTP on localhost port 1025. Use Mailpit or choose the configured file transport for local testing.

```powershell
dotnet tool restore
dotnet restore EduHub.slnx
dotnet dev-certs https --trust
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\MSSQLLocalDB;Database=EduHub_Local;Integrated Security=true;TrustServerCertificate=true" --project src/EduHub.Web
dotnet user-secrets set "Media:ConnectionString" "UseDevelopmentStorage=true" --project src/EduHub.Web
dotnet ef database update --project src/EduHub.Data --startup-project src/EduHub.Web
dotnet run --project src/EduHub.Web --launch-profile https
```

The database command above targets the new local database configured in the preceding command. For an existing database, inspect the incremental SQL and verify a backup first. Set `Seed:AdminEmail` and `Seed:AdminPassword` in user secrets when bootstrapping a local Admin. Secret values and test credentials belong outside Git.

Open **https://localhost:7021** or use the URL printed by the application. Check **/health** for liveness and **/health/ready** for SQL connectivity. The [Stripe sandbox walkthrough](docs/operations/slice-7-stripe-cli-walkthrough.md) covers provider settings and test transactions. Configure `Certificates:PublicBaseUrl` to the deployed HTTPS origin for LinkedIn links.

## Verify the release

```powershell
dotnet build EduHub.slnx -c Release
dotnet test EduHub.slnx -c Release -m:1
dotnet publish src/EduHub.Web -c Release -o publish
```

The latest local Release run passed **399 tests**. Integration tests use isolated LocalDB databases. Browser verification covered three viewport widths using disposable data. See the [system test report](docs/testing/test-report.md) and [manual acceptance checklist](docs/testing/manual-acceptance-checklist.md).

## Architecture and documentation

| Area | Implementation |
| --- | --- |
| UI and routes | ASP.NET Core MVC, Razor, Bootstrap, Video.js and Chart.js |
| Domain workflows | EduHub.Services, including authorization rules, quiz grading, enrollment, review, certificate and reporting services |
| Data and integration | EduHub.Data, EF Core 10, ASP.NET Core Identity, SQL Server, Azure Blob Storage and Stripe |
| PDF and public verification | iText Community 9.5.0, certificate snapshots and unique codes |

Start with the [graduation handover](docs/HANDOVER.md) for user guides and actual implementation diagrams. See [requirements traceability](docs/requirements/traceability-matrix.md), [project status](docs/PROJECT_STATUS.md), [security audit](docs/testing/security-audit.md) and the [Azure deployment guide](docs/deployment/DEPLOYMENT_GUIDE.md) for evidence, scope and remaining production gates.

For the demonstration, start local Azurite and run `powershell -NoProfile -File tools/Start-EduHubDemo.ps1`. Use the disposable account details the script prints. See [final acceptance and demo instructions](docs/FINAL_ACCEPTANCE.md) and the [Azure readiness checklist](docs/deployment/FINAL_READINESS_CHECKLIST.md).
