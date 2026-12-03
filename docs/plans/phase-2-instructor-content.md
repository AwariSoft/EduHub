# Phase 2 — Week 2: Course Workflow, Builder, Video, Q&A

Index: [MASTER_PLAN.md](MASTER_PLAN.md). Global DoD (MASTER_PLAN §4) applies to every task. Fields per task: Reqs · Deps · Risk · Skills · Migration · Files · Steps · Acceptance · Tests · DoD.

**Week goal:** instructor creates a course with video lessons, submits it, admin approves, student enrolls free and streams.

### W2-01 — Design proposal: instructor workspace and builder (docs only)
- **Reqs:** CLAUDE.md frontend rule, PD-04. **Deps:** W1-11. **Risk:** L. **Skills:** eduhub-frontend, figma (read-only, targeted nodes). **Migration:** none.
- **Files:** `docs/design/proposals/instructor-workspace.md`.
- **Steps:** wireframes (ASCII or Figma links) for dashboard, course list, course form, curriculum builder, upload, quiz builder, Q&A, announcements, earnings; reuse Student-workspace components; states and responsive notes.
- **Acceptance:** each instructor FR maps to a screen; owner approves.
- **Tests:** none. **DoD:** proposal approved and linked from PROJECT_STATUS.

### W2-02 — Domain-event infrastructure (Observer)
- **Reqs:** FR-LRN-08, NFR-ARCH-05, ADR-0006. **Deps:** W1-05. **Risk:** M. **Skills:** eduhub-backend. **Migration:** none.
- **Files:** Services `Events/{IDomainEvent,IDomainEventHandler<T>,IDomainEventDispatcher}`; `UnitOfWork` collects events and dispatches **after** successful commit; handler failures logged, never roll back the commit.
- **Acceptance:** handlers run only after commit; failed handler does not fail the request; no event on rollback.
- **Tests:** unit dispatcher tests; integration commit/rollback test.
- **DoD:** handler registration by assembly scan, documented.

### W2-03 — Platform settings entity and service
- **Reqs:** FR-ADM-07 (data), BR-20, Q-04/12/22/23. **Deps:** W1-08. **Risk:** L. **Skills:** eduhub-database. **Migration:** **M05 PlatformSettings**.
- **Files:** `PlatformSetting` (Key, Value, UpdatedUtc), `IPlatformSettingsService` (typed getters: CommissionPercent, MaxUploadBytes, AllowedVideoTypes, Currency); defaults seeded by migration.
- **Acceptance:** commission percent comes from the Q-04 answer, now decided as 20% (stripe plan O1), configured as `Commerce:CommissionPercent` and snapshotted per order item. Its source is the configuration section, so `PlatformSetting` must not be a second commission source; if a settings table is still built, it must be the only source and the config key must be removed. Invalid values rejected.
- **Tests:** unit validation; integration read/update.
- **DoD:** UI deferred to W4-06 (documented).

### W2-04 — Media storage adapter (Blob/Azurite, SAS)
- **Reqs:** FR-VID-01, NFR-TECH-04, ADR-0007/0008. **Deps:** W1-03. **Risk:** M. **Skills:** eduhub-backend, eduhub-security. **Migration:** none.
- **Files:** Services `IMediaStorage` (CreateUploadSas, CreateReadSas, Exists, Delete, Upload small blobs); `AzureBlobMediaStorage`; options `Media:*`; containers `videos-raw`, `videos`, `thumbnails`.
- **Steps:** least-privilege, short-lived SAS; server-generated blob names (GUID) — never client names; write-only upload SAS.
- **Acceptance:** works against Azurite; read SAS expires; containers private.
- **Tests:** integration vs Azurite (skipped with clear message if Azurite is down); unit for name generation.
- **DoD:** no connection strings in repo.

### W2-05 — Course service and lifecycle state machine
- **Reqs:** FR-COURSE-01..05, FR-BLD-03/04/06, BR-01..04/22, Q-15/16/21. **Deps:** W2-02, W2-03, W1-10. **Risk:** H. **Skills:** eduhub-backend, eduhub-security. **Migration:** none.
- **Files:** `ICourseService`; `CourseLifecycle` (Draft→PendingApproval→Published→Unpublished/Archived; reject→Draft); DTOs; ownership checks; soft delete (blocked or archived if enrollments exist); RowVersion concurrency handling; events `CourseSubmitted`, `CoursePublished`.
- **Steps:** all transitions in one class; only approved instructors create; edits to published courses follow Q-15 (re-approval only when lessons added/removed).
- **Acceptance:** illegal transitions throw; another instructor’s course is 404/403; concurrent edit gives conflict.
- **Tests:** transition table tests (every pair); ownership tests; concurrency test; `AC-FR-COURSE-*`.
- **DoD:** state diagram in `docs/architecture` updated if different.

### W2-06 — Instructor workspace shell and course create/edit UI
- **Reqs:** FR-COURSE-01..03/10. **Deps:** W2-01, W2-04, W2-05. **Risk:** M. **Skills:** eduhub-frontend, eduhub-security. **Migration:** none.
- **Files:** Area `Instructor` (controllers, views, `_WorkspaceLayout`); course list/create/edit view models; thumbnail upload (image type + size + magic-byte check, re-encoded name); validation messages.
- **Acceptance:** create/edit/delete own course; invalid thumbnail rejected; area closed to non-instructors.
- **Tests:** integration auth + validation; upload type tests; responsive check.
- **DoD:** screens match approved W2-01 proposal.

### W2-07 — Sections/lessons service and drag-drop builder
- **Reqs:** FR-COURSE-08/09, FR-BLD-01/08, AD-10. **Deps:** W2-06. **Risk:** M. **Skills:** eduhub-frontend, eduhub-backend. **Migration:** none.
- **Files:** `ICurriculumService` (add/edit/delete/reorder section and lesson, mark free preview); builder view + `builder.js` using SortableJS; reorder endpoint accepts ordered id list and validates ownership of every id.
- **Acceptance:** reorder persists; ids from another course rejected; keyboard alternative (move up/down buttons) present.
- **Tests:** unit reorder logic; integration reorder IDOR test.
- **DoD:** a11y check of the sortable list.

### W2-08 — VideoAsset and direct-to-Blob upload UI
- **Reqs:** FR-VID-01/05/06, Q-23. **Deps:** W2-07, W2-04. **Risk:** H. **Skills:** eduhub-database, eduhub-backend, eduhub-security. **Migration:** **M06 VideoAsset**.
- **Files:** `VideoAsset` (LessonId, RawBlob, ProcessedBlob, Status Pending/Processing/Ready/Failed, Attempts, Error, DurationSeconds); `IVideoUploadService` (issue SAS after validating type/size from settings; confirm upload); upload JS with progress and retry; replace-video flow.
- **Acceptance:** upload goes browser→Blob; invalid type/size refused server-side before SAS; confirm creates Pending asset; only lesson owner.
- **Tests:** service unit tests; integration with Azurite; IDOR test.
- **DoD:** limits read from platform settings.

### W2-09 — FFmpeg processing worker and auto thumbnail
- **Reqs:** FR-VID-02/03, AD-01/03/05. **Deps:** W2-08. **Risk:** H. **Skills:** eduhub-backend. **Migration:** none.
- **Files:** `IVideoProcessor` (`FfmpegVideoProcessor`, `FakeVideoProcessor` in tests); `VideoProcessingHostedService` polling Pending rows with row-claim (UPDLOCK/status compare) and retry limit; transcode to 720p H.264/AAC MP4 faststart, extract thumbnail, read duration; delete raw after success; ffmpeg path via config; process args built without shell interpolation.
- **Acceptance:** Pending→Ready on a sample file locally; corrupt file→Failed with message; restart-safe (stuck Processing re-queued).
- **Tests:** unit with fake processor (state transitions, retry); one manual/real ffmpeg integration test marked `Category=Ffmpeg`.
- **DoD:** limitation recorded: single instance only.

### W2-10 — Free enrollment
- **Reqs:** FR-ENR-01/02, FR-PAY-05, BR-05..08. **Deps:** W2-05. **Risk:** L. **Skills:** eduhub-backend, eduhub-security. **Migration:** none.
- **Files:** `IEnrollmentService.EnrollFreeAsync`; button on course detail; "My learning" list; event `StudentEnrolled`.
- **Acceptance:** only price-0 published courses; duplicate enrollment idempotent (no error, no second row); instructor cannot enroll own course.
- **Tests:** unit; integration duplicate/race; price-tamper test (client price ignored).
- **DoD:** none extra.

### W2-11 — Secure streaming endpoint and learn-page shell
- **Reqs:** FR-VID-04/07, FR-LRN-01/06, AD-02. **Deps:** W2-09, W2-10. **Risk:** H. **Skills:** eduhub-security, eduhub-backend. **Migration:** none.
- **Files:** `IStreamingService.GetPlaybackUrlAsync(lessonId)` (checks enrollment, owner, admin, or free-preview) returning a 2-hour bucketed SAS URL (CDN base when configured); `LearnController` shell page with curriculum sidebar.
- **Acceptance:** not enrolled → 403; draft lesson not playable except owner/admin; URL expires; no raw blob path exposed.
- **Tests:** access matrix tests (guest/other student/enrolled/owner/admin/free-preview); unit for bucket math with fake clock.
- **DoD:** documented that SAS sharing is by design (AD-02).

### W2-12 — Course preview and submit for approval
- **Reqs:** FR-BLD-02/07, BR-04, D-01. **Deps:** W2-09, W2-11. **Risk:** M. **Skills:** eduhub-backend, eduhub-frontend. **Migration:** none.
- **Files:** preview action (owner sees student view); `SubmitForApproval` with readiness checklist (title, description, thumbnail, ≥1 section, ≥1 lesson, all videos Ready).
- **Acceptance:** incomplete course cannot be submitted and checklist says why; submit locks editing per Q-15.
- **Tests:** checklist unit tests; integration submit flow.
- **DoD:** none extra.

### W2-13 — Admin course approval workflow
- **Reqs:** FR-ADM-02/08, FR-CAT-06. **Deps:** W2-12. **Risk:** M. **Skills:** eduhub-backend, eduhub-frontend. **Migration:** **M07 ApprovalDecision**.
- **Files:** `ApprovalDecision` (CourseId, AdminId, Decision, Reason, Utc); `IApprovalService`; Area `Admin` minimal queue (list pending, approve, reject with required reason); also approve/reject instructor applications (completes W1-10 limitation); events `CourseApproved/Rejected`, `InstructorApproved`.
- **Acceptance:** approve → Published, visible in catalog; reject → Draft with reason; non-admin 403; decision audit row written.
- **Tests:** service unit; integration role tests; catalog visibility test.
- **DoD:** UI uses Student-pattern table; full admin UI later.

### W2-14 — Instructor dashboard: enrollment statistics
- **Reqs:** FR-COURSE-06/07/10 (enrollment part), PD-07. **Deps:** W2-10, W2-06. **Risk:** L. **Skills:** eduhub-frontend, eduhub-backend. **Migration:** none.
- **Files:** `IInstructorStatsService` (enrollments per course, last 30 days series); dashboard with Chart.js line + table; empty state.
- **Acceptance:** counts only own courses; empty state for none.
- **Tests:** unit aggregation; integration ownership.
- **DoD:** no revenue placeholder shown.

### W2-15 — Course Q&A
- **Reqs:** FR-QA-01/02. **Deps:** W2-11. **Risk:** M. **Skills:** eduhub-backend, eduhub-security. **Migration:** **M08 QaThreads**.
- **Files:** `QaQuestion`, `QaAnswer`; `IQaService`; learn-page Q&A tab; instructor reply list; event `QuestionAnswered`.
- **Acceptance:** only enrolled students ask; only course instructor answers; output encoded (XSS); paging.
- **Tests:** access matrix; XSS test; unit.
- **DoD:** none extra.

### W2-16 — Course announcements
- **Reqs:** FR-ANN-01/02. **Deps:** W2-11. **Risk:** L. **Skills:** eduhub-backend. **Migration:** **M09 Announcements**.
- **Files:** `Announcement`; `IAnnouncementService`; instructor create/list; student view on learn page; event `AnnouncementPosted`.
- **Acceptance:** only owner posts; only enrolled see; text encoded.
- **Tests:** access matrix; unit.
- **DoD:** none extra.

### W2-17 — Bulk lesson-video upload (Tier 3)
- **Reqs:** FR-BLD-05. **Deps:** W2-09. **Risk:** M. **Skills:** eduhub-frontend, eduhub-backend. **Migration:** none.
- **Files:** multi-file picker creating lessons from file names, reusing W2-08 SAS flow; per-file progress.
- **Acceptance:** N files → N lessons with Pending assets; failures reported per file.
- **Tests:** unit lesson creation; integration partial-failure.
- **DoD:** cut first if behind schedule.

## Phase gate
- [ ] W2-01…W2-16 done (W2-17 optional) · [ ] M05–M09 applied · [ ] demo: create→upload→submit→approve→enroll→stream · [ ] access-matrix tests green · [ ] PROJECT_STATUS updated.
