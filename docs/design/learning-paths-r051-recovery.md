# R05.1 — Learning Paths (candidate)

Design source: [updated Figma](https://www.figma.com/design/rIcoWLJU7zcDSsrV9ME6Jf/Untitled), listing 55:2, 55:9, 55:16 and details 55:968, 55:995, 55:1014. Green visual system is intentionally scoped to path pages.

- Admin curates 1–30 ordered course IDs; path publication requires all courses available. A joined path's course sequence is immutable. Drafting/unpublishing is supported; no destructive delete action.
- Public paths require publication, nonempty sequence, and every course published, not deleted, with active approved instructor. Hidden steps cause the entire path to be hidden. No private video data is projected.
- Student membership and saved state share one composite-key record. Joining is free and idempotent; saving uses explicit desired state. Course access is still controlled by the existing enrollment/commerce services. No additional payment or enrollment records are created by joining.
- Progress is the proportion of constituent courses with Completed enrollment status. Revoked/cancelled access does not count. Lesson-level progress, prerequisites that actually lock independent courses, project/quiz enforcement, path certificate issuance, mentor messaging and notifications are deferred; they are not represented as functioning features. No fictional learner progress or course catalog is seeded.
- This MVP filters duration and paginates after materializing matching path cards; acceptable for small graduation-project data, not an unbounded production catalog. Further scaling and concurrent-write retry handling are deferred. Admin editor uses ordered IDs and a visible course lookup instead of drag-and-drop (no dedicated admin Figma frame).
- The new migration must be scaffolded locally using EF 10 and reviewed before applying. Existing nine migrations and master checkpoint are not modified. Build and tests not executed by package author. Asset retrieval and responsive comparison pending.
