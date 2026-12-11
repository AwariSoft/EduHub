# Patch 04F — Instructor authorization hardening

Baseline: audited fb187469fad920c5a07da3adfa3e79a295fb53fe plus patches 04B–04E. Keep the local 04E Razor variable rename and generated 04B migration; this patch does not touch either.

## Contract

The existing InstructorOnly policy now requires authentication, the Instructor role claim, a valid user ID, current DB Instructor membership, IsActive, EmailConfirmed and an Approved instructor profile. A scoped EF Core authorization handler runs a fresh read-only existence query at evaluation time, regardless of the InstructorVerification feature switch. Existing approved instructors without verification applications are not forced to reapply. The single-role workflow, security-stamp behavior and resource ownership checks remain unchanged. A status/role change blocks subsequent authorization evaluations, not operations already authorized and in flight. Database errors do not grant access.

All 12 instructor area controllers inherit InstructorAreaController; no AllowAnonymous override was found in that area. The separate public thumbnail endpoint now requires this policy for private owner access. Admin/public thumbnail behavior is unchanged. The account menu, notifications and password/profile routing use the policy instead of only an Instructor claim. Students have an application link in their account menu when verification is enabled and retain their Student workspace while pending. No new role or account-revocation administration UI is introduced.

## Local validation

Stop the app. Apply the Git patch with `git -c core.whitespace=cr-at-eol apply --check <path>` and then `git -c core.whitespace=cr-at-eol apply <path>`. Build in Release with warnings as errors. Run tests with an isolated LocalDB; never use the hosted database for testing. Ensure the generated 04B migration is present.

```
dotnet build EduHub.slnx -c Release -warnaserror
dotnet test EduHub.slnx -c Release --no-build --filter "FullyQualifiedName~Instructor_role_alone_cannot_access_any_teaching_controller|FullyQualifiedName~Instructor_policy_rechecks_database_even_with_unchanged_authenticated_claims|FullyQualifiedName~InstructorApplicationWizardTests|FullyQualifiedName~CourseCompletion_CreateUploadPersistAndRemove_WithOwnerOnlyDraftAccess"
dotnet test EduHub.slnx -c Release --no-build
```

Seven additional theory cases: missing/pending/rejected profile despite Instructor role, and approval/activity/email/role removal while a principal retains its role claim. Existing wizard tests now verify pending Student direct POST denial and post-approval instructor access with a new login. Existing thumbnail test now checks private access after loss of email confirmation. Expected cumulative count 465 if the previous 458-case target was met; counts must be verified locally.

Manual: use the isolated 04E environment. Existing draft/pending Student can see the application and use Student features, but direct instructor URLs must deny access. Existing approved instructor can open the dashboard and create-course form. After approval, sign in again. Real evidence submission still requires working scan configuration. Do not bypass malware scanning, deploy, or merge the unfinished module. No new migration, packages, settings, or Azure changes.

## Boundaries

This is a targeted instructor HTTP authorization hardening patch, not a complete security audit of all services. Current per-request checks do not cancel in-flight operations or previously issued media SAS tokens. Role-based admin and student policies are not redesigned. No live cloud or .NET compilation tests have been run by the patch author; local verification is required.

References: https://learn.microsoft.com/en-us/aspnet/core/security/authorization/policies ; https://learn.microsoft.com/en-us/aspnet/core/security/authorization/dependencyinjection ; https://cheatsheetseries.owasp.org/cheatsheets/Authorization_Cheat_Sheet.html
