# R05 Public catalog recovery candidate

Baseline: d9ac5a4 plus R03/R04 recovery. Prompt 11 / W1-11. Public browsing and detail routes `/courses` and `/courses/{id}`. The Figma course directory (1:2) is My Courses, and the course detail (1:2191) is an authenticated video player. Public styling is adapted from landing discovery (1:6641), not claimed pixel-perfect to an absent public detail frame.

- Database-backed keyword search (including tags), category, instructor, difficulty, free/paid, sorting and 9-item pagination.
- Published, non-deleted courses with approved active instructors only; details use identical visibility and return 404 otherwise.
- Public curriculum metadata only; no protected lesson descriptions, storage IDs or playback URLs. Existing cart/free enrollment actions remain authoritative. No new payment, schema or enrollment mutation implementation.
- Existing R03 assets and styles reused; neutral branded artwork for real courses until a safe thumbnail delivery mechanism is implemented. No fake catalog data.
- Learning Paths (R05.1), My Courses (R08), player (Prompt 19), actual thumbnail delivery (R07), reviews (Prompt 21), bookmarks (Prompt 19) are not implemented here.
- Test-mode paid checkout only; no live readiness claim.
- Acceptance pending local build, SQL Server integration tests and responsive browser review. R03/R04 evidence remains separate. This addendum is not a completion claim for the original traceability matrix or PROJECT_STATUS.
