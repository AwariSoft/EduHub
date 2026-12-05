# Manual acceptance checklist

Use disposable accounts, isolated SQL Server and private Blob storage or Azurite. Use Stripe test mode for any provider operation.

- [ ] Check Student, Instructor and Admin dashboards at 1440, 834 and 390 CSS pixels.
- [ ] Create an Instructor draft with thumbnail, curriculum and a processed lesson video. Submit it as the owning Instructor.
- [ ] Reject it as Admin with a reason. Reopen and resubmit as the Instructor, then approve as Admin. Verify public visibility before and after approval.
- [ ] Enroll in a free published course. For paid enrollment, use a Stripe test checkout and check the settled receipt, order, enrollment and replay idempotency.
- [ ] Play a lesson, reload after pausing, test resume and complete the curriculum. Create, edit and remove a note, then bookmark and remove a bookmark.
- [ ] Verify section and final quiz gating, incorrect result, retake, persisted pass and withheld answers before submission.
- [ ] Download the eligible certificate. Check personalized content, guest verification, invalid code and configured LinkedIn URL.
- [ ] Post a 1–5 star review after eligibility, edit it, vote using another account and moderate as Admin.
- [ ] Deactivate and reactivate a test account. Check that unauthorized roles and account IDs cannot reach management operations.
- [ ] Reconcile a partial refund in the test provider, then a full refund. Compare confirmed ledger entries, receipt and course access. Keep prior orders and learning history.
- [ ] Check reporting date filters, currency grouping, CSV contents and the empty period. Cross-check amounts against the test ledger.
- [ ] Use keyboard only for confirmation controls and dialogs. Check focus visibility, input labels and announced errors.
- [ ] Check the production-like staging release against the Azure deployment smoke checklist before release.
