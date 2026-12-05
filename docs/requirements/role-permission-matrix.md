# EduHub — Role and Permission Matrix

Part of the [SRS](SRS.md) package. The PDF requires three roles with specific permissions but does not list them, so the matrix below is `[INF]` from the stated features (FR-AUTH-01, FR-AUTH-03). Rows marked `[OPEN]` depend on Q-nn.

**Legend:** ✔ allowed · ✔own only the actor's own resources · ✔enrolled only for enrolled students · — not allowed. Guest = not logged in. An Admin may do anything an Instructor or Student can do for support and moderation, unless a cell says otherwise.

## 1. Capability matrix

| Capability | FR | Guest | Student | Instructor | Admin |
|---|---|---|---|---|---|
| Register, log in, reset password | FR-AUTH-04 | ✔ | ✔ | ✔ | ✔ |
| Edit own profile and preferences | FR-AUTH-05, FR-AUTH-06 | — | ✔own | ✔own | ✔own |
| Apply to become instructor `[OPEN]` Q-07 | FR-AUTH-07 | — | ✔ | — | — |
| Approve instructor applications `[OPEN]` | FR-AUTH-07 | — | — | — | ✔ |
| Browse, filter, search, view Published courses | FR-CAT-01..04, FR-CAT-06, FR-CAT-07 | ✔ | ✔ | ✔ | ✔ |
| View non-Published courses | FR-CAT-06 | — | — | ✔own | ✔ |
| Manage categories and subcategories | FR-CAT-05, FR-ADM-03 | — | — | — | ✔ |
| Manage tags | FR-ADM-04 | — | — | — | ✔ |
| Create course, edit, set price, discount, level | FR-COURSE-01..04, FR-COURSE-09 | — | — | ✔own | ✔ |
| Delete course | FR-COURSE-05 | — | — | ✔own | ✔ |
| Instructor dashboard and statistics | FR-COURSE-06, FR-COURSE-07, FR-COURSE-10 | — | — | ✔own | ✔ |
| Build curriculum, drag-and-drop, bulk upload | FR-BLD-01, FR-BLD-05, FR-BLD-08, FR-COURSE-08 | — | — | ✔own | — |
| Preview course, save draft | FR-BLD-02, FR-BLD-03 | — | — | ✔own | ✔ |
| Submit for approval ("publish") | FR-BLD-04, FR-BLD-06, FR-BLD-07 | — | — | ✔own | — |
| Approve or reject course, unpublish | FR-ADM-02, FR-ADM-08, FR-ADM-09, FR-ADM-10 | — | — | — | ✔ |
| Upload video, see processing status | FR-VID-01..03, FR-VID-05, FR-VID-06 | — | — | ✔own | — |
| Receive signed video URL | FR-VID-04, FR-VID-07 | — | ✔enrolled only | ✔own | ✔ |
| Watch free-preview lesson `[OPEN]` Q-21 | FR-LRN-06 | ✔ | ✔ | ✔ | ✔ |
| Post Q&A question | FR-QA-02 | — | ✔enrolled only | — | — |
| Answer Q&A | FR-QA-01 | — | — | ✔own | ✔ |
| Manage announcements | FR-ANN-01 | — | — | ✔own | ✔ |
| See announcements | FR-ANN-02 | — | ✔enrolled only | ✔own | ✔ |
| Play video, track progress, progress bar | FR-LRN-01..03, FR-LRN-07..10 | — | ✔enrolled only | ✔own (preview) | ✔ |
| Notes and bookmarks | FR-LRN-04, FR-LRN-05 | — | ✔own | — | — |
| Cart and checkout | FR-CART-01..03 | — | ✔ | — | — |
| Enroll free course | FR-ENR-01, FR-ENR-02, FR-PAY-05 | — | ✔ | — | — |
| Pay with Stripe, use coupon | FR-PAY-01, FR-PAY-02, FR-PAY-04, FR-PAY-08, FR-PAY-09, FR-PAY-11 | — | ✔ | — | — |
| Purchase history, receipts | FR-PAY-06, FR-PAY-07 | — | ✔own | — | ✔ (all) |
| Create coupons and promotions | FR-PAY-02, FR-PAY-03 | — | — | ✔own courses `[OPEN]` Q-06 | ✔ (site-wide) |
| Refund `[OPEN]` Q-05 | FR-PAY-10 | — | — | — | ✔ |
| Create quizzes | FR-QUIZ-01..04, FR-QUIZ-06, FR-QUIZ-09 | — | — | ✔own | — |
| Take quiz, see results | FR-QUIZ-05, FR-QUIZ-07, FR-QUIZ-08, FR-QUIZ-10 | — | ✔enrolled only | — | — |
| Rate and review, edit own review | FR-REV-01, FR-REV-02, FR-REV-05, FR-REV-06, FR-REV-08 | — | ✔enrolled only | — | — |
| See rating average and count | FR-REV-03 | ✔ | ✔ | ✔ | ✔ |
| Helpful vote | FR-REV-04 | — | ✔ (not own review) | ✔ | ✔ |
| Remove review `[PROP]` | FR-REV-07 | — | — | — | ✔ |
| Certificate: receive and download | FR-CERT-01..03, FR-CERT-06, FR-CERT-07 | — | ✔own | — | — |
| Share certificate to LinkedIn | FR-CERT-05 | — | ✔own | — | — |
| Verify certificate (public) | FR-CERT-04 | ✔ | ✔ | ✔ | ✔ |
| Revoke certificate `[PROP]` | FR-CERT-08 | — | — | — | ✔ |
| Manage users (deactivate, reactivate) | FR-ADM-01 | — | — | — | ✔ |
| Sales and revenue reports | FR-ADM-05, FR-ADM-06 | — | — | — | ✔ |
| Analytics charts | FR-ANL-01..07 | — | — | ✔own courses only | ✔ (all) |
| Platform settings | FR-ADM-07 | — | — | — | ✔ |
| Receive notifications | FR-NOT-01, FR-NOT-02 | — | ✔ | ✔ | ✔ |
| Role enforcement itself | FR-AUTH-01..03, FR-AUTH-08 | — | — | — | ✔ (seed) |
| Browse seeded demo data | FR-CAT-08, FR-CAT-09 | ✔ | ✔ | ✔ | ✔ |
| Deploy, operate (system, not a user role) | FR-DEP-01..06 | — | — | — | ops |

## 2. Ownership rules `[INF]`

1. An instructor can read and change only courses where they are the owner (A-10).
2. A student can read and change only their own notes, bookmarks, cart, orders, attempts, reviews and certificates.
3. Access to lesson content requires an Enrollment, except the owner, Admin, and preview lessons if adopted.
4. Instructor analytics are limited to the instructor's own courses and earnings.
5. A deactivated user has no access (BR-26).
6. Every action is checked on the server. Hiding a button is not a permission control (NFR-SEC-04).
