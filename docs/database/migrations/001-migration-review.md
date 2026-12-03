# Migration 001 review: `InitIdentityAndProfiles`

**Status:** generated, reviewed, **NOT applied**.
**Migration:** `src/EduHub.Data/Migrations/20261127174223_InitIdentityAndProfiles.cs` (+ `.Designer.cs`, `ApplicationDbContextModelSnapshot.cs`), namespace `EduHub.Data.Migrations`.
**Scripts:** `001-initial-migration.sql`, `001-initial-migration-idempotent.sql`.
**Tooling:** dotnet-ef 10.0.0 (local manifest), EF Core 10.0.0, SDK 11.0.100.
**Target:** LocalDB, database `EduHub_Dev` (connection string in user-secrets, not in the repo).

## Scope
The DbContext maps only Identity and the two profile entities. There are no other business entities yet, so the single migration is the whole model. The name is accurate. This differs from the plan's M01/M02 split; the split was dropped because both ran in the same task and nothing is deployed.

## Tables
| Table | Key | Notes |
|---|---|---|
| AspNetUsers | `Id int IDENTITY` | `DisplayName nvarchar(200) NOT NULL`, `CreatedAtUtc datetime2 NOT NULL`, `IsActive bit NOT NULL DEFAULT 1`, standard Identity columns |
| AspNetRoles | `Id int IDENTITY` | `Name`/`NormalizedName` nvarchar(256) |
| AspNetUserRoles | (UserId, RoleId) | both FKs cascade |
| AspNetUserClaims, AspNetRoleClaims, AspNetUserLogins, AspNetUserTokens | Identity standard | FKs cascade to user or role |
| StudentProfiles | `StudentId` (= user id) | `Preferences nvarchar(2000) NULL`; FK to AspNetUsers, cascade |
| InstructorProfiles | `InstructorProfileId` (= user id) | `Bio nvarchar(2000) NULL`, `ApprovalStatus int NOT NULL`, `AppliedAtUtc datetime2 NOT NULL`, `DecidedAtUtc datetime2 NULL`; FK to AspNetUsers, cascade |

## Indexes and constraints
- Unique: `UserNameIndex` (NormalizedUserName, filtered NOT NULL), `RoleNameIndex` (NormalizedName, filtered NOT NULL).
- Non-unique: `EmailIndex` (NormalizedEmail), plus FK indexes on RoleId, UserId and the UserRoles RoleId.
- Email uniqueness is enforced by Identity (`RequireUniqueEmail`) at application level only. `EmailIndex` is not unique, which is the Identity default.
- 1:1 profiles are guaranteed by the shared primary key.
- No CHECK constraints and no monetary columns exist in this migration.
- Timestamps are `datetime2` and written as UTC by the application. There is no DB default for `CreatedAtUtc`.

## Findings and risks
1. **Destructive operations:** none. The migration only creates tables and indexes, with no drops or alters. The history table is created only if missing.
2. **Brand-new schema:** the database must be empty of these tables. If `EduHub_Dev` already has AspNet* tables, `CREATE TABLE` fails and the transaction rolls back, so it is safe but blocked.
3. **Cascade deletes:** deleting a user removes its profiles and Identity rows. Users are deactivated (`IsActive`), not deleted, so this is acceptable for now. Revisit when courses and payments reference users (those FKs must use Restrict).
4. **Enum stored as int:** `ApprovalStatus` has no CHECK constraint. Application code is the only guard.
5. **`nvarchar(max)` Identity columns** (PasswordHash, SecurityStamp, etc.) are the Identity defaults.
6. **Pending model changes:** none, per `dotnet ef migrations has-pending-model-changes`.
7. **No seed data in the migration.** Roles and the admin come from `IdentitySeeder` at app start, from user-secrets. The admin password is never in the repo.

## Safety checks
- `Database:AutoMigrate` is `false` in `appsettings.Development.json`.
- Design-time operations build the host but do not run code after `builder.Build()`, so the `InitializeEduHubAsync` seeding and migration call in `Program.cs` is not executed.
- No design-time factory exists and none was needed; the startup project supplies the context.

## Package findings (see report)
- `Microsoft.Extensions.DependencyInjection.Abstractions 11.0.0` is a direct reference in Data and Services. It is not required by another package. It is a newer major than EF Core 10, and the build and tooling work, but it is not aligned with .NET 10. Aligning to 10.0.0 is recommended and needs approval.
- `System.Security.Cryptography.Pkcs 9.0.4` (High) comes transitively via `Microsoft.EntityFrameworkCore.SqlServer 10.0.0` → `Microsoft.Data.SqlClient 6.1.1`. `System.Security.Cryptography.Xml 9.0.0` (High) is also flagged in Data. `NU1902/NU1903` are suppressed in `EduHub.Data.csproj` only; the other projects still build.
