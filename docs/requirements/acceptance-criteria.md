# EduHub — Acceptance Criteria

Part of the [SRS](SRS.md) package. One testable criterion (Given/When/Then, shortened to G/W/T) for each functional requirement. IDs: `AC-<FR id>`. Items for `[OPEN]` requirements are written against the **proposed** default and change if the answer to the linked Q-nn differs. `[PROP]` items are optional.

## Week 1 — Setup, data, auth, browsing

| AC | G/W/T |
|---|---|
| AC-FR-AUTH-01 | G the system is running, W roles are listed, T exactly Student, Instructor, Admin exist. |
| AC-FR-AUTH-02 | G a registered user, W they log in with correct credentials, T an Identity session is created. |
| AC-FR-AUTH-03 | G a Student, W they request an instructor-only or admin-only page, T access is denied (403 or redirect). |
| AC-FR-AUTH-04 | G a visitor, W they register, log out, log in and use password reset, T each step succeeds and a wrong password fails. |
| AC-FR-AUTH-05 | G a Student, W they save preferences, T they persist and reload. |
| AC-FR-AUTH-06 | G an Instructor, W they open their profile, T bio and earnings total show (earnings per BR-20 once Q-04 is decided). |
| AC-FR-AUTH-07 | G a Student, W they apply to become an instructor and an Admin approves, T their role becomes Instructor (Q-07). |
| AC-FR-AUTH-08 | G a fresh database, W the app starts, T one Admin exists from configuration and no public page can create another. |
| AC-FR-CAT-01 | G seeded courses, W a guest opens the courses page, T Published courses appear. |
| AC-FR-CAT-02 | G courses of several levels and prices, W the user filters by level and price, T only matching courses remain. |
| AC-FR-CAT-03 | G a course titled "Python Basics", W the user searches "python", T it is returned. |
| AC-FR-CAT-04 | G categories with subcategories, W the user selects a subcategory, T only its courses show. |
| AC-FR-CAT-05 | G an Admin, W they add a subcategory under a category, T it appears in navigation. |
| AC-FR-CAT-06 | G a Draft and a Published course, W a guest browses, T only the Published one is listed. |
| AC-FR-CAT-07 | G a Published course, W opened, T description, curriculum, instructor, price, rating and count are shown. |
| AC-FR-CAT-08 | G more courses than a page holds, W the user sorts by newest, T order is correct and pages navigate (`[PROP]`). |
| AC-FR-CAT-09 | G a fresh database after seeding, W the courses page opens, T sample courses and categories exist. |

## Week 2 — Instructor tools and video

| AC | G/W/T |
|---|---|
| AC-FR-COURSE-01 | G an Instructor, W they submit title, description and thumbnail, T a Draft course exists with the image stored. |
| AC-FR-COURSE-02 | G the course form, W saved, T title, description, price, level, thumbnail and status are persisted. |
| AC-FR-COURSE-03 | G a Draft, W the instructor sets a price and a discount, T both are saved and the effective price shows. |
| AC-FR-COURSE-04 | G an owned course, W edited, T the change is saved. Another instructor's attempt fails. |
| AC-FR-COURSE-05 | G an owned course with no enrollments, W deleted, T it is removed. With enrollments, T it is soft-deleted and enrolled students keep access (Q-16). |
| AC-FR-COURSE-06 | G a course with 3 paid enrollments, W the instructor opens statistics, T enrollment count and revenue equal the stored orders. |
| AC-FR-COURSE-07 | G a course, W the instructor opens details, T enrollments over time and per-student rows show. |
| AC-FR-COURSE-08 | G a course, W the instructor adds sections and lessons, T they save in order. |
| AC-FR-COURSE-09 | G a lesson, W saved with a video, T video URL and duration are stored. |
| AC-FR-COURSE-10 | G an Instructor, W they open the dashboard, T courses, statistics and revenue are reachable from it. |
| AC-FR-BLD-01 | G a curriculum, W the instructor drags a lesson to another position or section, T the new order persists after reload. |
| AC-FR-BLD-02 | G a Draft, W the instructor previews, T they see the student view with no enrollment record created. |
| AC-FR-BLD-03 | G an incomplete course, W saved as draft, T state is Draft and it is invisible to students. |
| AC-FR-BLD-04 | G a complete Draft, W the instructor presses Publish, T state is Pending Approval and the course is still invisible to students. |
| AC-FR-BLD-05 | G a section, W the instructor uploads 5 files at once, T five lessons are created. |
| AC-FR-BLD-06 | G a course, W it moves through the workflow, T only transitions allowed by BR-01 succeed. |
| AC-FR-BLD-07 | G a course with no lessons, W submitted, T it is refused with a list of missing items. |
| AC-FR-BLD-08 | G the builder page, W used end to end, T sections, lessons, upload, preview and submit all work from one interface. |
| AC-FR-VID-01 | G an Instructor, W they upload an MP4, T the file is in Azure Blob Storage. |
| AC-FR-VID-02 | G an uploaded video, W processing finishes, T a compressed version exists and is smaller than the original for a typical input. |
| AC-FR-VID-03 | G an uploaded video, W processing finishes, T a thumbnail image exists. |
| AC-FR-VID-04 | G an enrolled student, W they open a lesson, T the player uses a signed URL that stops working after expiry; a non-enrolled user gets none. |
| AC-FR-VID-05 | G a large upload, W in progress, T progress is shown; on failure a retry is offered. |
| AC-FR-VID-06 | G a non-video or oversized file, W uploaded, T it is rejected with a message (limits per Q-23). |
| AC-FR-VID-07 | G a deployed site, W a video plays, T the media host is the CDN endpoint. |
| AC-FR-QA-01 | G a student question, W the instructor replies, T the reply shows under the question. |
| AC-FR-QA-02 | G an enrolled student, W they post a question, T it is saved; a non-enrolled user cannot. |
| AC-FR-ANN-01 | G an Instructor, W they create, edit and delete an announcement, T each change is persisted. |
| AC-FR-ANN-02 | G an announcement, W an enrolled student opens the course, T it is displayed. |

## Week 3 — Learning, payments, quizzes, reviews

| AC | G/W/T |
|---|---|
| AC-FR-LRN-01 | G an enrolled student, W a lesson opens, T Video.js plays with play, pause, seek, speed and fullscreen controls. |
| AC-FR-LRN-02 | G a lesson, W watched to the threshold (≥90% proposed), T it is marked completed without a click. |
| AC-FR-LRN-03 | G 2 of 4 lessons completed, W the course page opens, T the bar shows 50%. |
| AC-FR-LRN-04 | G a playing lesson, W the student saves a note, T it is stored with a timestamp and listed later. |
| AC-FR-LRN-05 | G a lesson, W bookmarked, T it appears in "My bookmarks"; toggling again removes it. |
| AC-FR-LRN-06 | G a non-enrolled user, W they request lesson media, T the request is denied. |
| AC-FR-LRN-07 | G a lesson stopped at 4:10, W reopened, T playback resumes near 4:10 (`[PROP]`). |
| AC-FR-LRN-08 | G a lesson completion, W it happens, T the progress, completion check and notification subscribers each receive the event. |
| AC-FR-LRN-09 | G the progress UI, W a page loads or a file uploads, T Progress.js indicators display (Q-14). |
| AC-FR-LRN-10 | G an enrolled student, W they study a course, T video, progress, notes and bookmarks all work. |
| AC-FR-ENR-01 | G a free course, W a student enrolls, T access opens immediately. For a paid course, T access opens only after payment. |
| AC-FR-ENR-02 | G an enrolled student, W they try to enroll again, T no duplicate row is created. |
| AC-FR-CART-01 | G two courses, W added and checked out, T one order holds both. |
| AC-FR-CART-02 | G items in the cart, W the user logs out and in, T the items remain. |
| AC-FR-CART-03 | G an owned course, W added to the cart, T it is refused; adding twice leaves one item. |
| AC-FR-PAY-01 | G a cart, W checkout runs with a Stripe test card, T payment succeeds with no card data stored by EduHub. |
| AC-FR-PAY-02 | G a valid coupon, W applied, T the discount reduces the total. |
| AC-FR-PAY-03 | G an active promotion, W a course price is shown, T the discounted price is shown. |
| AC-FR-PAY-04 | G a new pricing rule, W added as a strategy, T no existing strategy code changes and totals follow BR-06. |
| AC-FR-PAY-05 | G a price-0 course and a priced course, W both are listed, T both can be enrolled in as required. |
| AC-FR-PAY-06 | G two past orders, W the student opens history, T both appear with date and total. |
| AC-FR-PAY-07 | G a paid order, W a receipt is opened, T it shows items, discounts, total, date and order number. |
| AC-FR-PAY-08 | G a paid Stripe event, W the webhook arrives with a valid signature, T enrollments are created; an invalid signature is rejected. |
| AC-FR-PAY-09 | G a declined card, W checkout ends, T no enrollment exists and the cart is kept. |
| AC-FR-PAY-10 | G a paid order, W an Admin refunds it, T Stripe refund is issued and access removed (Q-05, `[OPEN]`). |
| AC-FR-PAY-11 | G the platform, W a full purchase is made, T Stripe, order, receipt and enrollment all work together. |
| AC-FR-QUIZ-01 | G an Instructor, W they add a quiz at the end of a section and one at the course end, T both are saved. |
| AC-FR-QUIZ-02 | G a multiple-choice question, W answered, T it is scored correctly. |
| AC-FR-QUIZ-03 | G a true/false question, W answered, T it is scored correctly. |
| AC-FR-QUIZ-04 | G a fill-in-the-blank question, W answered, T it is scored by the matching rule (Q-20). |
| AC-FR-QUIZ-05 | G a submitted quiz, W scored, T the result and each explanation show instantly. |
| AC-FR-QUIZ-06 | G a minimum score of 70%, W a student scores 69% then 70%, T the first fails and the second passes. |
| AC-FR-QUIZ-07 | G two attempts, W history opens, T both are stored with answers, score, time. |
| AC-FR-QUIZ-08 | G a failed quiz, W the student retries, T a new attempt is allowed per Q-02, `[OPEN]`. |
| AC-FR-QUIZ-09 | G the answer "Paris", W a student types " paris ", T it is accepted under the proposed rule. |
| AC-FR-QUIZ-10 | G a quiz with all three types, W taken end to end, T it works. |
| AC-FR-REV-01 | G an eligible student, W they pick 1 to 5 stars, T the rating is saved; 0 or 6 is rejected. |
| AC-FR-REV-02 | G an eligible student, W they write a review, T it is saved and displayed. |
| AC-FR-REV-03 | G ratings 5 and 4, W the course is shown, T the average 4.5 and count 2 are displayed. |
| AC-FR-REV-04 | G a review, W another user marks it helpful, T the count is 1; a second vote by the same user is refused. |
| AC-FR-REV-05 | G a student below the progress threshold, W the form opens, T it is hidden with an explanation (Q-03, `[OPEN]`). |
| AC-FR-REV-06 | G a student with one review, W they submit again, T the first is updated; the author can edit or delete it. |
| AC-FR-REV-07 | G an abusive review, W an Admin removes it, T it disappears and the average updates (`[PROP]`). |
| AC-FR-REV-08 | G the platform, W rating, review, average and vote are exercised, T all work. |
| AC-FR-NOT-01 | G a lesson completion, W it occurs, T the Observer notifies registered subscribers. |
| AC-FR-NOT-02 | G a trigger from BR-28, W it occurs, T the user sees an in-app notification (channel per Q-08, `[OPEN]`). |

## Week 4 — Certificates, admin, analytics, deployment

| AC | G/W/T |
|---|---|
| AC-FR-CERT-01 | G a completed course, W certificate generation runs, T a valid PDF is produced using iText 7+. |
| AC-FR-CERT-02 | G a certificate, W opened, T it shows the student's name, course title and completion date. |
| AC-FR-CERT-03 | G two certificates, W issued, T their codes differ and are unguessable. |
| AC-FR-CERT-04 | G a valid code, W a guest opens the verification page, T name, course, date and status show, with no login needed. An unknown code shows "not found". |
| AC-FR-CERT-05 | G a certificate, W the student chooses Share, T LinkedIn opens with the certificate details or verification URL prefilled (Q-18). |
| AC-FR-CERT-06 | G the last lesson (and required quizzes, Q-01) completed, W the event fires, T the certificate is created automatically within a minute. |
| AC-FR-CERT-07 | G an issued certificate, W the student clicks download, T the same PDF is returned. |
| AC-FR-CERT-08 | G an issued certificate, W an Admin revokes it, T verification shows "revoked" (`[PROP]`). |
| AC-FR-ADM-01 | G a student user, W an Admin deactivates them, T they cannot log in; reactivating restores access. |
| AC-FR-ADM-02 | G a Pending course, W an Admin approves, T it is Published and visible; on reject with a reason, T it returns to the instructor. |
| AC-FR-ADM-03 | G categories, W an Admin edits them, T browsing reflects the change. |
| AC-FR-ADM-04 | G a tag, W an Admin creates it, T it can be attached to a course (semantics per Q-11, `[OPEN]`). |
| AC-FR-ADM-05 | G orders in a date range, W the sales report opens, T totals match the stored orders. |
| AC-FR-ADM-06 | G orders over time, W revenue analytics open, T figures match sales reports. |
| AC-FR-ADM-07 | G a changed setting such as commission %, W saved, T new calculations use it without redeploy. |
| AC-FR-ADM-08 | G an approval decision, W recorded, T admin, time, outcome and reason are stored. |
| AC-FR-ADM-09 | G a decision, W made, T the instructor sees a notification. |
| AC-FR-ADM-10 | G an Admin, W they open the dashboard, T users, approvals, categories, reports and settings are reachable. |
| AC-FR-ANL-01 | G sales data, W opened, T a Chart.js chart ranks best-selling courses. |
| AC-FR-ANL-02 | G enrollments and completions, W opened, T a chart shows completion rate per course. |
| AC-FR-ANL-03 | G orders, W opened, T a chart shows earnings per instructor, consistent with BR-20. |
| AC-FR-ANL-04 | G activity data, W opened, T a chart shows the agreed engagement metrics (definition pending, `[OPEN]`). |
| AC-FR-ANL-05 | G orders over 6 months, W opened, T a chart shows revenue by period. |
| AC-FR-ANL-06 | G any analytics page, W inspected, T the charts are produced by Chart.js. |
| AC-FR-ANL-07 | G the platform, W all reports and charts are viewed, T they load and agree with each other. |
| AC-FR-DEP-01 | G the deployed URL, W opened over HTTPS, T the site runs on Azure App Service. |
| AC-FR-DEP-02 | G a video, W played in production, T it is served through the CDN. |
| AC-FR-DEP-03 | G production, W an upload runs, T the file lands in the Azure Blob container. |
| AC-FR-DEP-04 | G a load test script, W run against production-like data, T results are recorded and issues addressed. |
| AC-FR-DEP-05 | G a cached page such as the category tree, W requested twice, T the second request avoids the database. |
| AC-FR-DEP-06 | G the delivery package, W reviewed, T deployment documentation lets a new person redeploy. |

## Non-functional spot checks

| AC | G/W/T |
|---|---|
| AC-NFR-ARCH-01 | G the solution, W projects are listed, T `EduHub.Web`, `EduHub.Services`, `EduHub.Data` exist and Web has no reference to Data except through DI registration. |
| AC-NFR-SEC-01 | G a blob URL without a signature, W requested, T it returns 403. |
| AC-NFR-SEC-06 | G the repository, W searched for keys, T no secrets appear. |
| AC-NFR-DOC-01..04 | G the final package, W reviewed, T architecture, setup, user guides and deployment docs exist. |
