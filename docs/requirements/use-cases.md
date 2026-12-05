# EduHub — Use Cases

Part of the [SRS](SRS.md) package. Each use case lists its actor, trigger, flow, alternates, pre/postconditions and links. Tags: `[PDF]` · `[INF]` · `[OPEN]`. Rules referenced as BR-nn are in [business-rules.md](business-rules.md).

## Index

| ID | Name | Actor | Tag |
|---|---|---|---|
| UC-01 | Browse, filter and search courses | Guest, Student | `[PDF]` |
| UC-02 | View course details | Guest, Student | `[INF]` |
| UC-03 | Register account | Guest | `[INF]` |
| UC-04 | Log in and log out | all | `[INF]` |
| UC-05 | Manage profile and preferences | Student, Instructor | `[PDF]` |
| UC-06 | Manage shopping cart | Student | `[PDF]` |
| UC-07 | Enroll in a free course | Student | `[PDF]` |
| UC-08 | Check out paid courses with Stripe | Student, Stripe | `[PDF]` |
| UC-09 | Apply a coupon | Student | `[PDF]` |
| UC-10 | View purchase history and receipts | Student | `[PDF]` |
| UC-11 | Watch a lesson with automatic progress | Student | `[PDF]` |
| UC-12 | Take notes and bookmark lessons | Student | `[PDF]` |
| UC-13 | Take a quiz | Student | `[PDF]` |
| UC-14 | Rate and review a course; vote helpful | Student | `[PDF]` |
| UC-15 | Ask and answer course questions | Student, Instructor | `[PDF]` |
| UC-16 | Earn and download a certificate | Student, Background worker | `[PDF]` |
| UC-17 | Verify a certificate; share to LinkedIn | Guest, Student | `[PDF]` |
| UC-18 | Create and edit a course | Instructor | `[PDF]` |
| UC-19 | Build the curriculum (drag-and-drop, bulk upload) | Instructor | `[PDF]` |
| UC-20 | Upload and process a video | Instructor, Background worker | `[PDF]` |
| UC-21 | Preview, save draft and submit for approval | Instructor | `[PDF]` reconciled |
| UC-22 | Manage course announcements | Instructor | `[PDF]` |
| UC-23 | View instructor dashboard, statistics and revenue | Instructor | `[PDF]` |
| UC-24 | Review and approve or reject a course | Admin | `[PDF]` |
| UC-25 | Manage users | Admin | `[PDF]` |
| UC-26 | Manage categories and tags | Admin | `[PDF]` |
| UC-27 | View sales reports and analytics | Admin, Instructor | `[PDF]` |
| UC-28 | Configure platform settings | Admin | `[PDF]` |
| UC-29 | Create a quiz | Instructor | `[PDF]` |
| UC-30 | Process Stripe webhook | Stripe, system | `[INF]` |
| UC-31 | Delete a course | Instructor | `[PDF]` |
| UC-32 | Apply to become an instructor | Student | `[OPEN]` Q-07 |

---

## UC-01 Browse, filter and search courses
- **Actor:** Guest, Student. **Pre:** none. **Links:** FR-CAT-01..05, BR-02.
- **Flow:** 1) Open the courses page. 2) System lists Published courses. 3) User picks a category or subcategory, applies filters, or types a search. 4) System updates the list.
- **Alternates:** No result → "no courses found" with the option to clear filters.
- **Post:** none.

## UC-02 View course details
- **Actor:** Guest, Student. **Links:** FR-CAT-07, FR-REV-03.
- **Flow:** Open a course → system shows description, curriculum, instructor, price, rating and review count → user can add to cart, enroll, or (if enrolled) continue.
- **Alternates:** Not Published → not found, except for owner and admins.

## UC-03 Register account
- **Actor:** Guest. **Links:** FR-AUTH-01, FR-AUTH-02, FR-AUTH-04.
- **Flow:** Enter name, email, password → system validates → account created as Student → signed in.
- **Alternates:** Email already used; weak password → error shown.

## UC-04 Log in and log out
- **Actor:** all. **Links:** FR-AUTH-02, FR-AUTH-04, BR-26.
- **Flow:** Enter credentials → system authenticates → redirects by role. Logout ends the session.
- **Alternates:** Wrong password (lockout after repeated failures); deactivated account refused; forgot password sends a reset link.

## UC-05 Manage profile and preferences
- **Actor:** Student, Instructor. **Links:** FR-AUTH-05, FR-AUTH-06.
- **Flow:** Open profile → edit name, photo, bio (instructor) or preferences (student) → save.

## UC-06 Manage shopping cart
- **Actor:** Student. **Links:** FR-CART-01..03, BR-08.
- **Flow:** Add courses from detail pages → open cart → remove items → proceed to checkout.
- **Alternates:** Course already owned → refused. Course no longer Published → removed with a message.

## UC-07 Enroll in a free course
- **Actor:** Student. **Pre:** logged in. **Links:** FR-ENR-01, FR-PAY-05, BR-10.
- **Flow:** Click Enroll → system creates enrollment → opens the course.
- **Post:** Enrollment exists; enrollment notification raised (Observer).

## UC-08 Check out paid courses with Stripe
- **Actor:** Student, Stripe. **Pre:** logged in, cart not empty. **Links:** FR-PAY-01, FR-PAY-08, FR-PAY-09, FR-ENR-01, BR-06, BR-09, NFR-SEC-02.
- **Flow:** 1) Student starts checkout. 2) System recomputes prices on the server. 3) System creates an order and sends the student to Stripe. 4) Student pays. 5) Stripe confirms via webhook (UC-30). 6) System marks the order paid, creates enrollments, issues a receipt, clears the cart.
- **Alternates:** Payment declined or cancelled → no enrollment, cart kept, message shown. Webhook delayed → order stays Pending and the page shows "confirming payment".
- **Post:** Order and enrollments exist atomically (Unit of Work).

## UC-09 Apply a coupon
- **Actor:** Student. **Links:** FR-PAY-02..04, BR-06, BR-07.
- **Flow:** Enter code in cart → system validates → price strategies recompute → new total shown.
- **Alternates:** Invalid, expired or exhausted code → message; total unchanged.

## UC-10 View purchase history and receipts
- **Actor:** Student. **Links:** FR-PAY-06, FR-PAY-07.
- **Flow:** Open "My purchases" → list of orders → open one → view or download receipt.

## UC-11 Watch a lesson with automatic progress
- **Actor:** Student. **Pre:** enrolled. **Links:** FR-LRN-01..03, FR-LRN-06, FR-LRN-08, FR-VID-04, BR-11, BR-12, BR-24.
- **Flow:** Open a lesson → system issues a signed URL → Video.js plays → at the completion threshold the lesson is marked completed → progress bar updates → Observer notifies subscribers (completion check, notifications).
- **Alternates:** Not enrolled → access denied. URL expired → system reissues.
- **Post:** LessonProgress stored. If BR-13 is met, UC-16 starts.

## UC-12 Take notes and bookmark lessons
- **Actor:** Student. **Links:** FR-LRN-04, FR-LRN-05.
- **Flow:** While watching, add a note (with timestamp) or toggle the bookmark → both are listed under "My notes" and "My bookmarks".

## UC-13 Take a quiz
- **Actor:** Student. **Links:** FR-QUIZ-02..07, BR-14, BR-15.
- **Flow:** Open quiz → answer questions (multiple choice, true/false, fill-in-the-blank) → submit → system scores → instant result with explanations, pass or fail against the minimum score.
- **Alternates:** Fail → retake per Q-02 policy.
- **Post:** Attempt recorded. May trigger completion check.

## UC-14 Rate and review a course; vote helpful
- **Actor:** Student. **Links:** FR-REV-01..06, BR-16, BR-17.
- **Flow:** Open the review form → choose 1–5 stars, write text → submit → average and count update. Other students mark reviews helpful.
- **Alternates:** Not eligible → form hidden with explanation. Second review → edits the existing one.

## UC-15 Ask and answer course questions
- **Actor:** Student, Instructor. **Links:** FR-QA-01, FR-QA-02, BR-27.
- **Flow:** Student posts a question → instructor is notified → instructor replies → student is notified.

## UC-16 Earn and download a certificate
- **Actor:** Student, Background worker. **Links:** FR-CERT-01..03, FR-CERT-06, FR-CERT-07, BR-13, BR-18.
- **Flow:** Completion rule met → worker generates a PDF with name, course title, completion date and a unique code → stores it → notifies the student → student downloads it.
- **Alternates:** Generation fails → retried; student sees "being prepared".

## UC-17 Verify a certificate; share to LinkedIn
- **Actor:** Guest, Student. **Links:** FR-CERT-04, FR-CERT-05, BR-19.
- **Flow:** Open the public verification page → enter a code (or follow a link) → system shows name, course, date, status. Student uses the LinkedIn share action.
- **Alternates:** Unknown code → "not found".

## UC-18 Create and edit a course
- **Actor:** Instructor. **Links:** FR-COURSE-01..04, BR-03.
- **Flow:** Create a course with title, description, level, price, discount and thumbnail → saved as Draft → edit anytime.

## UC-19 Build the curriculum
- **Actor:** Instructor. **Links:** FR-COURSE-08, FR-BLD-01, FR-BLD-05, FR-BLD-08.
- **Flow:** Add sections and lessons → reorder by drag-and-drop → bulk upload videos → each file becomes a lesson.
- **Alternates:** Invalid file rejected (FR-VID-06).

## UC-20 Upload and process a video
- **Actor:** Instructor, Background worker. **Links:** FR-VID-01..03, FR-VID-05, FR-VID-06, NFR-AVL-01.
- **Flow:** Upload to Blob → worker compresses with FFmpeg, generates thumbnail, records duration → lesson becomes ready.
- **Alternates:** Processing fails → retried, then marked Failed with a retry button.

## UC-21 Preview, save draft and submit for approval
- **Actor:** Instructor. **Links:** FR-BLD-02..04, FR-BLD-06, FR-BLD-07, BR-01, BR-04.
- **Flow:** Preview as a student → Save draft, or press Publish → system checks BR-04 → state becomes Pending Approval → admin notified.
- **Alternates:** Checks fail → list of missing items.

## UC-22 Manage course announcements
- **Actor:** Instructor. **Links:** FR-ANN-01, FR-ANN-02.
- **Flow:** Create, edit or delete an announcement → enrolled students see it and are notified.

## UC-23 View instructor dashboard, statistics and revenue
- **Actor:** Instructor. **Links:** FR-COURSE-06, FR-COURSE-07, FR-COURSE-10, FR-ANL-01..04, BR-20.
- **Flow:** Open the dashboard → see enrollments, revenue and charts per course and in total.

## UC-24 Review and approve or reject a course
- **Actor:** Admin. **Links:** FR-ADM-02, FR-ADM-08, FR-ADM-09, BR-01, BR-23.
- **Flow:** Open the approval queue → inspect course content → approve (becomes Published) or reject with a reason → instructor is notified.
- **Alternates:** Admin may unpublish a Published course.

## UC-25 Manage users
- **Actor:** Admin. **Links:** FR-ADM-01, BR-26.
- **Flow:** Search users → view → deactivate or reactivate; approve instructor applications if Q-07 adopts it.

## UC-26 Manage categories and tags
- **Actor:** Admin. **Links:** FR-ADM-03, FR-ADM-04, FR-CAT-05.
- **Flow:** Create, rename, reorder or remove categories, subcategories and tags.
- **Alternates:** Removing a category in use is blocked or requires reassignment.

## UC-27 View sales reports and analytics
- **Actor:** Admin, Instructor. **Links:** FR-ADM-05, FR-ADM-06, FR-ANL-01..07.
- **Flow:** Open reports → choose a period → see tables and Chart.js charts (best sellers, completion rates, instructor earnings, engagement, revenue trend).

## UC-28 Configure platform settings
- **Actor:** Admin. **Links:** FR-ADM-07, Q-12.
- **Flow:** Open settings → edit values (commission %, currency, certificate text, upload limits) → save; changes take effect without redeploy.

## UC-29 Create a quiz
- **Actor:** Instructor. **Links:** FR-QUIZ-01..06, FR-QUIZ-09.
- **Flow:** Choose a section or the course end → add questions of the three types with correct answers and explanations → set the minimum passing score → save.

## UC-30 Process Stripe webhook
- **Actor:** Stripe, system. **Links:** FR-PAY-08, NFR-SEC-08, NFR-AVL-02.
- **Flow:** Stripe calls the endpoint → system verifies the signature → if the order is not yet paid, marks it paid and creates enrollments in one transaction → responds 200.
- **Alternates:** Bad signature → rejected. Duplicate event → ignored (idempotent).

## UC-31 Delete a course
- **Actor:** Instructor. **Links:** FR-COURSE-05, BR-22.
- **Flow:** Instructor confirms deletion → system soft-deletes if enrollments exist, otherwise removes it.

## UC-32 Apply to become an instructor
- **Actor:** Student. **Links:** FR-AUTH-07, BR-29. **Tag:** `[OPEN]` Q-07.
- **Flow (proposed):** Student submits an application → admin approves in UC-25 → role changes to Instructor.
