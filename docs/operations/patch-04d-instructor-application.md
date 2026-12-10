# Patch 04D — applicant wizard and status tracking

Baseline: audited main fb18746 + 04B + 04C. No migration in this phase. Requires the generated 04B migration to have been applied to the isolated test/development database before enabling the wizard. Do not deploy to production yet.

## Feature switches

- `InstructorVerification:Enabled=false` (default): existing behavior, new application route forbidden. Old approval workflow still active.
- `InstructorVerification:Enabled=true`: new applicant routes active; legacy application POST redirects and legacy administrator decisions are disabled in the service. Admin queue/review return conflict until 04E. Do not toggle back to legacy after accepting real new applications. Use a disposable DB for this intermediate phase.
- `InstructorDocuments:Enabled=false`: wizard draft fields still usable; uploads disabled.
- `InstructorDocuments:Enabled=true`: 04C private Azure evidence adapter; enable only with a test storage environment.
- `InstructorDocuments:TrustDefenderIndexTags=false`: no documents become clean, submit blocked. Enabling this setting is the explicitly limited 04C demonstration integration, not a tamper-resistant production scanner. No fake clean verdict in production.

Do not use the production SQL database or real instructor CVs for testing. Set the connection string via a temporary PowerShell process environment variable, and use existing test factory for automated tests. Do not apply 04B migration to your shared hosted database until the completed module is approved. Keep real Azure data separate.

## Routes

`/Profile/ApplyToTeach` routes to `/InstructorApplication` when enabled. GET does not create a draft. Start/Save/Upload/Refresh/Remove/Submit are antiforgery-protected POSTs. Download is an authorized GET attachment with no-store and nosniff. Save posts only step fields and a rowversion; stale saves rejected. Submission loads the tracked draft before verifying clean evidence, records the declaration and submits in one SaveChanges. Roles remain unchanged; 04E implements review/role transition. The prior revision remains immutable; a new revision requires new evidence and declaration. Latest application is displayed; older revision status history is listed (no older detail/download UI yet).

The four steps are server-rendered, responsive Bootstrap, no JS dependency. Step navigation does not autosave. Validation failures redirect with an error; unsaved input may need to be entered again. The declaration is a proposed v1 text, not a final legal/privacy agreement.

## Tests

Stop local web process, build with `dotnet build EduHub.slnx -c Release -warnaserror`, then run `dotnet test EduHub.slnx -c Release --no-build --filter "FullyQualifiedName~InstructorApplicationWizardTests"`. Four new HTTP integration tests exercise draft creation/save/submit, clean scan gate and consent, stale and foreign writes, CSRF, legacy admin bypass, revision history. Existing test factory defaults flags off and injects in-memory evidence only for explicitly configured tests. Run full regression. Expected baseline 452 if 448 prior tests passed. No cloud calls in new tests. Compilation/runtime not verified in patch generation environment.

## Next phase

04E: admin list/review/download/decisions, atomic profile/role changes, verified scan recheck and audit log. 04F authorization hardening. 04G notifications. 04H final security acceptance (including production-grade scanning, document lifecycle/retention and throttling). Do not merge or deploy intermediate 04D.
