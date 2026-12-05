# EduHub Release validation

Executed 2 December 2026 against application commit `841016b`. Test environments used separate LocalDB databases, browser fixture accounts, Chrome through Playwright and Azurite when media was required.

| Verification | Result |
| --- | --- |
| Architecture | 2 passed |
| SQL Server and HTTP integration | 290 passed |
| Unit | 106 passed |
| Total | 398 passed, 0 failed, 0 skipped |
| Combined browser regression | Learning, Instructor footer, reviews, certificates, course administration and sales reporting passed at 1440, 834 and 390 pixels where applicable |
| Quiz browser checkpoint | Section quiz, final quiz, failed result, retake and next/previous navigation passed in Prompt 20. The combined Release suite also reran the quiz lifecycle integration test |
| Stripe | Local tests covered settlement, signatures, replay, refunds and historical reconciliation. Earlier test-mode provider verification is documented in the Stripe runbook and project status |

Command: `dotnet test --no-build --no-restore -c Release -m:1` from the recovery worktree using the verified Release build.

The browser run verified MP4 playback, resume, completion, bookmarks, note CRUD, review create/edit and moderation, a downloaded certificate, anonymous verification, submission through public publication, account lifecycle, five chart groups, date filters and the exported CSV. Local browser media navigation may cancel obsolete range requests. No unsuccessful assertion remained in the combined run.

Reported gaps include hosted Azure smoke testing, live payment operations, production email delivery, full accessibility review and multilingual certificate rendering. The LinkedIn browser check validated the generated destination and arguments without signing into LinkedIn. See the [requirements coverage](requirements-coverage.md), [defect register](defect-register.md) and [manual checklist](manual-acceptance-checklist.md).
