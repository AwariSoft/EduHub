# Patch 04G — Instructor application notifications and transactional email

Baseline: fb187469 plus patches 04B–04F. Keep the generated 04B migration and local fixes. This patch does not edit the migration or create new tables.

## Behavior

The applicant receives an unread notification for each successful submission, approval, rejection or request for changes. Starting a draft, saving a step, beginning review and unsuccessful transitions do not produce messages. The notification uses the existing Approval enum (4) and `/InstructorApplication` link; the inbox distinguishes this link from course-review links. Each notification identifies its revision. Old notifications open the current application status page, not a historical detail screen.

The inbox record is written in the same EF Core SaveChanges/SQL transaction as the application transition. On approval, it is committed with the role change, instructor profile, decision, security stamp and audit entry. Invalid transitions, conflicts and rollbacks do not send mail. The existing concurrency and state-machine controls prevent normal replay from producing a duplicate notification.

Email is best-effort, after successful persistence/transaction commit, using the existing SMTP or File provider and branded HTML/plain-text template. Only the current active, email-confirmed applicant is eligible for email. The attempt uses a linked cancellation token with a ten-second timeout (cooperative). Failures are logged without the email address, reason, evidence or exception text; they do not undo the committed change. There is no durable email outbox, retry or guaranteed delivery; application and inbox are the authoritative status. A crash or canceled request after commit may lose the email. SMTP acceptance does not guarantee inbox delivery.

The four email subjects are:

- Instructor application received
- Instructor application approved
- Instructor application needs changes
- Instructor application decision

Reasons, scores, CVs, document URLs, portfolio and teaching demonstration URLs are deliberately omitted from email and inbox summaries. The authenticated status page contains applicant-facing feedback. These are transactional status notices, not marketing or optional instructor platform notifications. No automatic admin queue email is sent.

## Configuration

No new configuration key. `InstructorVerification:Enabled` gates the workflow as before. The existing `Email:Provider`, `Email:FileDirectory` and SMTP settings are reused. For instructor messages, only a configured HTTPS origin (no userinfo, path, query, fragment or loopback) in `Email:PublicBaseUrl` yields a clickable link. If absent/invalid, the message tells the applicant to sign in manually. Account confirmation and password-reset link generation and required-link validation are preserved.

For local testing keep the isolated LocalDB override and `Email:Provider=File`. Do not set the hosted URL for local test messages. On the hosted instance, when the full module is ready, the existing `Email__PublicBaseUrl=https://eduhub-depi.runasp.net` can supply the public origin. Do not enable production verification yet. Keep document scanning fail closed; no manually setting clean verdicts.

## Acceptance

Stop local web app before rebuilding. Confirm the 04F test factory correction `builder.UseSetting("Media:AuthoringEnabled", "true");` remains present (this patch does not touch that block). Keep local test database and fake storage isolated.

```powershell
dotnet build EduHub.slnx -c Release -warnaserror
dotnet test EduHub.slnx -c Release --no-build --filter "FullyQualifiedName~InstructorApplicationWizardTests|FullyQualifiedName~EmailMessageTests|FullyQualifiedName~AuthFlowTests"
dotnet test EduHub.slnx -c Release --no-build --logger trx --results-directory "D:\DEPI\EduHub-Audit\Patch04G"
```

Expected: 12 wizard cases (10 previously), 467 total from 465 baseline, 21 migrations. The submission and approval cases now each have a normal delivery and simulated mail-provider failure case; non-approval cases inspect the actual MIME files and verify no duplicate decision notifications. Invalid approval and rollback cases assert no mail/inbox message. The File provider tests check recipient, multipart MIME, content privacy and configured versus absent link. The existing auth tests exercise the unchanged account email behavior.

Build, test execution and actual SMTP/Azure delivery must be verified locally; the package is statically checked and patch-applied only. No automatic retry, live scanning, or manual end-to-end document submission is introduced by this phase.
