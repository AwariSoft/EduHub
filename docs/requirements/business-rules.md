# EduHub — Business Rules

Part of the [SRS](SRS.md) package. Tags: `[PDF]` · `[INF]` · `[PROP]` · `[OPEN]` (Q-nn in [assumptions-and-questions.md](assumptions-and-questions.md)). Rules marked `[OPEN]` give a **proposed** default that is not binding until approved.

## Course lifecycle and visibility

| ID | Rule | Tag | Related |
|---|---|---|---|
| BR-01 | Course states and transitions: Draft → Pending Approval (instructor submits) → Published (admin approves) or Rejected (admin rejects with reason). Rejected → Draft (instructor revises and may resubmit). Published → Unpublished (admin or owner) → Pending Approval (resubmit). Only Draft and Rejected courses are freely editable. | `[PDF]` reconciled, D-01 | FR-BLD-03, FR-BLD-04, FR-BLD-06, FR-ADM-02 |
| BR-02 | Only Published courses are visible in browsing and enrollable. Drafts, Pending and Rejected courses are visible only to the owner and admins. | `[INF]` | FR-CAT-06 |
| BR-03 | Editing a published course: metadata edits apply immediately; adding or removing lessons returns the course to Pending Approval. | `[OPEN]` Q-15 | FR-COURSE-04 |
| BR-04 | A course may be submitted only if it has title, description, thumbnail, level, price (0 allowed), at least one section, and at least one lesson whose video finished processing. | `[INF]` | FR-BLD-07 |
| BR-22 | Deleting a course with enrollments is a soft delete: it disappears from browsing, and enrolled students keep access. A course with no enrollments may be removed permanently. | `[OPEN]` Q-16 | FR-COURSE-05 |
| BR-23 | A rejection must include a reason shown to the instructor. Every decision is recorded (admin, time, outcome). | `[INF]` | FR-ADM-08 |

## Pricing, discounts and payment

| ID | Rule | Tag | Related |
|---|---|---|---|
| BR-05 | Price is zero or positive. A course with price 0 is free. | `[PDF]` free and paid | FR-PAY-05 |
| BR-06 | Effective price is computed by pricing strategies in this proposed order: base price → instructor discount → platform promotion → one coupon. The result is never below 0. | `[PDF]` Strategy; order `[OPEN]` Q-06 | FR-PAY-02..04, NFR-ARCH-04 |
| BR-07 | A coupon has a unique code and validity rules: active flag, optional start and end date, optional usage limit, optional course scope. Invalid, expired or exhausted coupons are rejected with a clear message. | `[PDF]` coupons; fields `[INF]` | FR-PAY-02 |
| BR-08 | A student can hold at most one enrollment per course. | `[INF]` from FR-ENR-02 | FR-ENR-02, FR-CART-03 |
| BR-09 | A paid enrollment is created only after payment is confirmed server-side. The amount charged equals the server-computed effective price, never a client-sent amount. | `[INF]` | FR-PAY-08 |
| BR-10 | A free course enrolls immediately, with no payment step. A paid course reduced to 0 by discounts is treated as free. | `[PDF]` + `[INF]` | FR-ENR-01 |
| BR-21 | Refunds (amended, plan O2). A confirmed **full** refund revokes the enrollments granted by that order only. Learning history and audit records are kept. Partial refunds never revoke access. | Q-05 decided | FR-PAY-10 |
| BR-20 | Instructor earnings = net sale amount × (100% − platform commission %). Commission is 20% (`Commerce:CommissionPercent`), snapshotted per order item and never changed by later setting changes or refunds. | Q-04 decided (plan O1) | FR-AUTH-06, FR-ANL-03 |

## Learning, quizzes and completion

| ID | Rule | Tag | Related |
|---|---|---|---|
| BR-11 | A lesson is completed automatically at ≥90% watched or at video end. | `[PDF]` auto; threshold `[OPEN]` Q-17 | FR-LRN-02 |
| BR-12 | Course progress % = completed lessons ÷ total lessons × 100, rounded down. | `[INF]` | FR-LRN-03 |
| BR-13 | A course is completed when all lessons are completed and all required quizzes are passed. | `[OPEN]` Q-01 | FR-CERT-06 |
| BR-14 | A quiz is passed when score % ≥ the quiz's minimum passing score, set by the instructor. | `[PDF]` | FR-QUIZ-06 |
| BR-15 | Quiz retakes: unlimited, the best score counts, a failed quiz does not lock later lessons. | `[OPEN]` Q-02 | FR-QUIZ-08 |
| BR-27 | Only enrolled students may post Q&A questions; only the owning instructor (and admins) answer. | `[INF]` | FR-QA-01, FR-QA-02 |
| BR-24 | Signed video URLs are issued only to: enrolled students, the owning instructor, admins, and (if adopted) anyone for instructor-marked free-preview lessons. | `[INF]`; preview `[OPEN]` Q-21 | FR-VID-04, FR-LRN-06 |
| BR-25 | Free-preview lessons: an instructor may mark some lessons viewable without enrollment. | `[PROP]` Q-21 | FR-LRN-06 |

## Reviews

| ID | Rule | Tag | Related |
|---|---|---|---|
| BR-16 | Review eligibility: enrolled students with ≥20% progress; one review per student per course. | `[OPEN]` Q-03; one-per-course `[INF]` | FR-REV-05, FR-REV-06 |
| BR-17 | Rating is an integer 1–5. Average rating is the mean of all ratings, shown with the count. A user may cast one helpful vote per review and not on their own review. | `[PDF]` rating; vote limits `[INF]` | FR-REV-01..04, FR-REV-06 |

## Certificates

| ID | Rule | Tag | Related |
|---|---|---|---|
| BR-18 | One certificate per student per completed course, issued automatically at completion. Name, course title and completion date are fixed at issue time and not changed afterwards. | `[PDF]` automatic; uniqueness `[INF]` | FR-CERT-01..03, FR-CERT-06 |
| BR-19 | Verification codes are unique and unguessable. The public page shows only name, course title, completion date and validity, no email or other personal data. | `[PDF]` code; limits `[INF]` | FR-CERT-03, FR-CERT-04, NFR-SEC-09 |

## Users and notifications

| ID | Rule | Tag | Related |
|---|---|---|---|
| BR-26 | A deactivated user cannot log in. Their data is kept. A deactivated instructor's published courses are hidden. | `[INF]` | FR-ADM-01 |
| BR-28 | Notification triggers (proposed): enrollment, course completion, certificate issued, approval decision, new answer in Q&A, new announcement. | `[OPEN]` Q-08 | FR-NOT-01, FR-NOT-02 |
| BR-29 | A user holds one role at a time. A user who becomes an instructor is no longer a student. | `[OPEN]` Q-07, A-15 | FR-AUTH-01, FR-AUTH-07 |
