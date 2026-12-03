# EduHub — Migration Strategy

How EF Core migrations are created, applied, seeded, and rolled back. Aligned with ADR-0014 and the four-week delivery.

## 1. Migration Workflow

| Step | Command | When |
|---|---|---|
| Local dev adds feature | `dotnet ef migrations add FeatureName -p EduHub.Data -s EduHub.Web` | Per feature (not per file) |
| Migration reviewed | `dotnet ef migrations script` in CI | Every PR |
| CI applies to LocalDB | `dotnet ef database update` in integration test container | Every build |
| Staging/prod deploy | `dotnet ef migrations bundle -o efbundle` → run bundle in pipeline before deploy | Production release |

**Naming:** `YYYYMMDDHHMMSS_FeatureName` (EF Core default). Small, focused migrations (one domain area).

## 2. Additive-First / Expand-Contract

| Phase | Action |
|---|---|
| Expand | Add new tables/columns with defaults or nullable. Never drop or rename. `RowVersion` on new tables from day 1. |
| Contract (later) | Remove old columns, drop unused tables, rename via separate migration after code no longer references them. |

This keeps deployments zero-downtime for the single-instance academic scope (ADR-0014).

## 3. Seeding Strategy

Static seed data only (no app startup seeding). Delivered via a dedicated migration (`HasData()`):

- **Admin user**: one row in `AspNetUsers` + `AspNetUserRoles` (Admin), email/password from configuration (Secret Manager / Azure Key Vault). Password hash pre-computed.
- **Categories**: root categories (Programming, Design, Business, etc.) with slugs.
- **Sample courses** (W1 browsing, FR-CAT-09): 5–10 Published courses with sections, lessons, dummy videos, thumbnail placeholders — enough for the catalog page to work in Week 1.

Seed migration runs once; `EnvironmentName` guard prevents re-seed.

## 4. Idempotency & Duplicate Prevention Invariants

The schema enforces these via unique indexes; migrations only add them:

| Invariant | Physical enforcement |
|---|---|
| No duplicate enrollment | `IX_Enrollment_Student_Course` unique |
| No duplicate certificate | `IX_Certificate_Enrollment` unique + `IX_Certificate_Code` unique |
| Payment idempotency | `IX_StripeEvent_EventId` unique; `IX_Enrollment_Student_Course` unique; Order/Enrollment/Cart in one transaction |
| One review per student per course | `IX_Review_Student_Course` unique |
| One helpful vote per user per review | `IX_ReviewHelpfulVote_Review_User` composite PK |
| One coupon code | `IX_Coupon_Code` unique |
| One cart per user | `IX_Cart_UserId` unique |
| One cart line per course | `IX_CartItem_Cart_Course` unique |

## 5. Rollback Plan

| Scenario | Action |
|---|---|
| Migration breaks build | Revert PR; no deploy. |
| Migration applies but logic bug | Fix code, add new migration (expand), redeploy. No down-migration. |
| Emergency production rollback | Redeploy previous package; since migrations are additive-first, old code works against new schema. If a breaking column was added, run a down-migration from a prior bundle (recorded in CI artifacts). |

## 6. Development Databases

- **Local**: SQL Server Express / LocalDB (both present on this machine). Connection string in user-secrets.
- **CI**: LocalDB in container (`dotnet ef database update`).
- **Staging / Prod**: Azure SQL Database (lowest tier that passes perf test). Same connection string pattern; managed identity used where supported.

## 7. Migration Owner

`EduHub.Data` owns all migrations. `EduHub.Web` and `EduHub.Services` do not reference `Microsoft.EntityFrameworkCore` beyond the DI registration (`AddEduHubData`).

## 8. Version Guard

Every migration file contains a comment with the corresponding FR/BR IDs it implements (e.g., `// FR-COURSE-01, FR-BLD-08`). The traceability matrix links to this.

## 9. Environment-Specific Settings

`appsettings.Development.json` sets `UseInMemoryDatabase` = false (always real SQL). `appsettings.Production.json` sets `MigrateOnStartup` = false (CI does it).

## 10. Future Upgrade Notes

- If scaling to multi-instance, switch `IMemoryCache` to distributed cache → new migration adds a `Cache` table if needed (out of scope).
- If auditing needs change, add a dedicated `AuditLog` table with CDC (out of scope).