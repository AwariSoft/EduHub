# EduHub final graduation acceptance

Review date 2 December 2026. Starting checkpoint `cfed3e7` on `recovery/original-workspaces`. The development migration history was verified at 20 migrations, ending with `20261202044635_AddAdministration`. The graduation demo uses separate resources.

Sources were the checked-in [project specification PDF](source/EduHub_ProjectDetails.pdf), the original Prompt 01–28 roadmap, [PROJECT_STATUS.md](PROJECT_STATUS.md), the [original Figma](https://www.figma.com/design/CTtIqTcIqCn11h7d4XDOGC/EduHub), the [handover](HANDOVER.md), the [security audit](testing/security-audit.md) and the [deployment guide](deployment/DEPLOYMENT_GUIDE.md). The repo and Downloads copies of the PDF had matching SHA-256 hashes. The exact suffixed filename in the acceptance request was unavailable. Earlier reports were used for historical evidence. Current browser, test, source and SQL observations are identified separately.

## Requirements completion matrix

| Original prompts | Requirement and implementation evidence | Acceptance |
| --- | --- | --- |
| 01–08 | Requirements, architecture, schema, design analysis, local CLI and solution. Three application projects and SQL Server migrations. Layer tests enforce dependency direction. Repository, unit of work, strategy, observer and DI implementations are documented in the handover. | Implemented and verified locally. Project-specific legacy skills are absent. |
| 09–11 | Identity registration, confirmation, password recovery, roles, protected namespaces, public catalog and course details. Bootstrap 5 and shared Razor navigation. | Implemented and verified locally. Hosted SMTP remains external. Google/GitHub controls represent optional OAuth provider integrations. |
| 12–15 | Course creation and editing, section/lesson management and ordering, preview, protected upload and FFmpeg handling, Q&A and announcements. Draft deletion preserves course data and refuses any draft with enrollments or orders. | Local authoring and per-file bulk ingestion use the same processor. Azure-hosted media configuration requires staging acceptance. |
| 16–18 | Free enrollment, student dashboard progress, cart, discounts, Stripe checkout, webhooks, ledger and receipts. | Local flow and persistence verified. Earlier external Stripe sandbox evidence exists. Hosted sandbox acceptance is pending. The current build validates test-mode keys only, so live payments also need an explicitly approved production change. |
| 19–20 | Video.js, notes, bookmarks, saved position, authorized playback, quiz creation, required quiz gating, transactional grade and attempt history. | Implemented and verified locally. Native progress elements are used. Progress.js was considered in the roadmap and is not installed. |
| 21–22 | Reviews, 20% eligibility, helpful votes, average rating, moderation, automatic PDF certification and guest verification. | Implemented and verified locally. D-02 approved iText Community in place of iTextSharp. Latin-script PDF and generated LinkedIn destination verified. Actual LinkedIn profile sharing, license selection and multilingual output remain open. |
| 23 | Instructor submission, approval/rejection/resubmission, user access, payments and refund history, categories, tags, commission settings and notification inbox. | Implemented and verified locally for the tested paths. Refunds initiate in Stripe Dashboard and reconcile through the webhook. |
| 24 | Date filters, sales, revenue, Chart.js, engagement, earnings, course completion and CSV. Revenue and refunds are currency-separated and assigned to settlement and ledger dates. | Implemented and verified locally. Hosted scale testing remains optional for the demo. |
| 25–26 | Read-only security findings, test coverage and reproducible local browser checks. | Implemented and verified locally. Broader accessibility and hosting security verification remain open. |
| 27–28 | Release publish, Azure design and checklist, CI package workflow, setup, user guides, diagrams and acceptance records. | Local package verified. Azure provisioning, deployment and hosted acceptance require owner approval and infrastructure. |

### Figma and controls

Consulted desktop, tablet and mobile frames for public homepage (70:41468/41735/42003), Student dashboard (9:7335/7792/8074), Instructor Create Course (18:56939/57097/57234), Admin dashboard (26:84277/84503/84716) and notifications (70:42985/43126/43237). Compare those with the applicable role views and earlier course, quiz, certificate, reports and approval checks in project status. The verified layout coverage is responsive functionality across the tested routes. Original dashboard compositions and notification layout still differ. A full screen-by-screen visual and interaction pass was not established. Gated quiz, archived course and pagination states intentionally disable unavailable actions. Notification controls now navigate to a real inbox.

### EF Core warning 10622 and financial preservation

The warning remains for the required `CartItem.Course` and `OrderItem.Course` relationships to the globally filtered Course entity. The targeted probes confirm that a plain required navigation can hide a row for a soft-deleted course and that the named filter bypass retains the relationship. Order history uses the soft-delete filter bypass and frozen order-line fields. Admin transaction details and reports query historical items and allocated refunds independently of the current catalog visibility. The cart includes otherwise hidden rows for unavailable-item handling and still denies purchasing unavailable courses. The warning describes query visibility. It does not delete SQL rows. Preserve the named filter bypass and snapshot use when adding queries.

## Demo execution

1. Use Windows with .NET 10, SQL Server LocalDB, a trusted ASP.NET HTTPS development certificate, FFmpeg and the Azurite Blob emulator on loopback port 10000.
2. Start Azurite and run `powershell -NoProfile -File tools/Start-EduHubDemo.ps1` from the recovery checkout. The script prints the local URL, three disposable accounts and the generated password. Optionally use `-Port 7444` or `-PrepareOnly`.
3. As Instructor, open Create Course, inspect curriculum and quiz authoring, or open **API Design for Review**. As Admin, review that submission, approve it, open notifications, and inspect payment and revenue results. The demo ledger has a seeded USD 100 settlement and USD 20 refund for USD 80 net across the selected period.
4. As Student, enroll in **Learn C# with EduHub**, watch the clip, take the section and final quizzes, submit a review and download the certificate. The seed also provides an already eligible certificate and an unpurchased paid course for cart demonstration.
5. For live sandbox checkout during the presentation, use the separate approved test-mode configuration from the [Stripe walkthrough](operations/slice-7-stripe-cli-walkthrough.md). The local script uses synthetic settlement data and leaves provider calls off.
6. Stop the app with Ctrl+C. Each run creates a new `EduHub_GraduationDemo_<GUID>` LocalDB database and uniquely named Azurite container and file directory. The script does not reset or reuse existing data.

For the bulk-upload demonstration, make two copies of the generated `demo.mp4` with distinct filenames. Select both from a draft section, wait for processing and refresh the curriculum. After submission, an Admin can preview the two lessons. See [Course video authoring](operations/media-authoring.md).

## Graduation delivery checklist

- [ ] Rehearse all three accounts and the browser walkthrough before presenting.
- [ ] Present the PDF, requirements mapping, verified build, test summary and deployment guide.
- [ ] Label all demonstration financial rows as fixtures. Use only the Stripe sandbox for a provider demonstration.
- [ ] Demonstrate local bulk upload and explain the hosted production gates. Exact whole-product Figma parity remains open. Treat OAuth, expanded visual polish and analytics scale tuning as optional enhancements.
- [ ] Confirm cloud credentials, billing approval, SMTP and Stripe event configuration using the [Azure readiness checklist](deployment/FINAL_READINESS_CHECKLIST.md).
- [ ] Keep production credentials outside the demo, source control and presentation materials.

## Final verification

The Release build succeeded with zero warnings and errors. The full suite passed 400/400 (2 architecture, 292 integration, 106 unit), with zero skipped. The separate EF10622 probes passed 3/3 and confirmed the runtime model warning remains. The final database history check still showed 20 development migrations. Playwright verified email registration to the local outbox, public navigation and responsive widths, signed video and free enrollment, quiz gating and passes, review persistence, certificate download, approval, notification read state and currency-separated reports against the disposable demo. Earlier end-to-end rejection/resubmission and administrative account changes were verified against isolated database fixtures. No external provider or Azure action was initiated during this acceptance pass.
The final Instructor pass created a draft, added a section and lesson, authored a final quiz and verified the confirmed draft deletion returned 404 on a subsequent edit request.

The media follow-up passed 402 Release tests and 31 targeted media tests. Playwright processed two imported videos and one rejected input, exercised replacement and a failed replacement, previewed a submitted video as Admin, and played an imported video in Video.js after enrollment. EF Core detected no schema changes and the development migration count stayed at 20.
