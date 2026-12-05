# EduHub — Functional Requirements

Part of the [SRS](SRS.md) package. Source IDs (e.g. `W2-05`) index PDF bullets in [traceability-matrix.md](traceability-matrix.md) section A.

**Tags:** `[PDF]` stated in the PDF · `[INF]` inferred · `[PROP]` proposed improvement · `[OPEN]` unresolved (Q-nn).
**Priority:** Must = `[PDF]` · Should = `[INF]` necessary behavior · Could = `[PROP]` · TBD = `[OPEN]`.
**Roles:** G Guest, S Student, I Instructor, A Admin, Sys system.

## 1. Authentication and users (AUTH)

| ID | Requirement | Tag | Source | Roles | Pri |
|---|---|---|---|---|---|
| FR-AUTH-01 | The system shall support three roles: Student, Instructor, Admin. | `[PDF]` | W1-04 | all | Must |
| FR-AUTH-02 | The system shall authenticate users with ASP.NET Identity. | `[PDF]` | T3, W1-D3 | all | Must |
| FR-AUTH-03 | Each role shall have specific permissions enforced on the server (see role-permission-matrix). | `[PDF]` | W1-04 | all | Must |
| FR-AUTH-04 | Users shall register, log in, log out and reset a forgotten password. | `[INF]` | W1-D3 | G | Should |
| FR-AUTH-05 | The system shall keep a student profile with preferences. | `[PDF]` | W1-02 | S | Must |
| FR-AUTH-06 | The system shall keep an instructor profile and instructor earnings. Earnings formula is unresolved. | `[PDF]` `[OPEN]` Q-04 | W1-02 | I | Must |
| FR-AUTH-07 | The system shall define how a user becomes an Instructor (self-select with admin approval proposed). | `[OPEN]` Q-07 | — | I, A | TBD |
| FR-AUTH-08 | The system shall create the first Admin account without a public sign-up path (seeded from configuration). | `[INF]` | — | A | Should |

## 2. Course browsing (CAT)

| ID | Requirement | Tag | Source | Roles | Pri |
|---|---|---|---|---|---|
| FR-CAT-01 | The system shall provide a course browsing page. | `[PDF]` | W1-D4 | G, S | Must |
| FR-CAT-02 | Browsing shall support filtering (at least by category, level, price, rating). | `[PDF]` filter set `[INF]` | W1-D4 | G, S | Must |
| FR-CAT-03 | Browsing shall support text search over course data. | `[PDF]` | W1-D4 | G, S | Must |
| FR-CAT-04 | Browsing shall support navigation by category and subcategory. | `[PDF]` | W1-D4 | G, S | Must |
| FR-CAT-05 | The system shall store course categories and subcategories. | `[PDF]` | W1-02 | A | Must |
| FR-CAT-06 | Only courses in Published state shall appear in browsing and search. | `[INF]` | W4-07 | G, S | Should |
| FR-CAT-07 | A course detail page shall show description, curriculum outline, instructor, price, rating and review count. | `[INF]` | W3-17 | G, S | Should |
| FR-CAT-08 | Browsing shall paginate and allow sorting (newest, rating, price). | `[PROP]` | — | G, S | Could |
| FR-CAT-09 | Week 1 shall include seeded sample courses so the browsing page is demonstrable before course creation exists. | `[INF]` CON-13 | W1-D4 | Sys | Should |

## 3. Course data and management (COURSE)

| ID | Requirement | Tag | Source | Roles | Pri |
|---|---|---|---|---|---|
| FR-COURSE-01 | Instructors shall create courses with a detailed description and a thumbnail image. | `[PDF]` | W2-01 | I | Must |
| FR-COURSE-02 | A course shall have title, description, price, level, thumbnail image and status. | `[PDF]` | W1-02 | I | Must |
| FR-COURSE-03 | Instructors shall set price, discounts and level. | `[PDF]` | W2-03 | I | Must |
| FR-COURSE-04 | Instructors shall edit their courses and course content. | `[PDF]` | W2-13 | I | Must |
| FR-COURSE-05 | Instructors shall delete their courses and content. Behavior when students are enrolled is unresolved (soft delete proposed). | `[PDF]` `[OPEN]` Q-16 | W2-13 | I | Must |
| FR-COURSE-06 | Instructors shall view enrollment statistics and revenue for their courses. | `[PDF]` | W2-04 | I | Must |
| FR-COURSE-07 | Instructors shall view detailed enrollment statistics per course. | `[PDF]` | W2-14 | I | Must |
| FR-COURSE-08 | Instructors shall organize content into sections and lessons. | `[PDF]` | W2-02 | I | Must |
| FR-COURSE-09 | The data model shall include sections/modules and lessons, each lesson holding a video URL and duration. | `[PDF]` | W1-02 | I | Must |
| FR-COURSE-10 | A comprehensive instructor dashboard shall gather course, content and statistics views. | `[PDF]` | W2-D1 | I | Must |

## 4. Course builder and lifecycle (BLD)

| ID | Requirement | Tag | Source | Roles | Pri |
|---|---|---|---|---|---|
| FR-BLD-01 | The builder shall offer drag-and-drop ordering of sections and lessons. | `[PDF]` | W2-09 | I | Must |
| FR-BLD-02 | Instructors shall preview a course before publishing. | `[PDF]` | W2-10 | I | Must |
| FR-BLD-03 | Instructors shall save a course as a draft. Drafts are visible only to the owner. | `[PDF]` | W2-11 | I | Must |
| FR-BLD-04 | Instructors shall "publish" a course. Per D-01 this submits the course for admin approval; it becomes visible only after approval. | `[PDF]` reconciled (CON-01) | W2-11, W4-07 | I | Must |
| FR-BLD-05 | The builder shall support bulk upload of lesson videos. | `[PDF]` | W2-12 | I | Must |
| FR-BLD-06 | A course shall have lifecycle states Draft, Pending Approval, Published, Rejected, Unpublished (see BR-01). | `[INF]` | W2-11, W4-07 | I, A | Should |
| FR-BLD-07 | Submission for approval shall be blocked until minimum content exists (see BR-04). | `[INF]` | W2-11 | I | Should |
| FR-BLD-08 | An interactive course builder shall integrate sections, lessons, uploads, preview and draft/publish. | `[PDF]` | W2-D3 | I | Must |

## 5. Video (VID)

| ID | Requirement | Tag | Source | Roles | Pri |
|---|---|---|---|---|---|
| FR-VID-01 | Instructors shall upload videos to Azure Blob Storage. | `[PDF]` | W2-05 | I | Must |
| FR-VID-02 | Uploaded videos shall be processed and compressed (FFmpeg background job, D-04). | `[PDF]` tool approved | W2-06 | Sys | Must |
| FR-VID-03 | The system shall generate a thumbnail for each video automatically. | `[PDF]` | W2-07 | Sys | Must |
| FR-VID-04 | Videos shall be streamed securely using signed URLs. | `[PDF]` | W2-08 | S, I | Must |
| FR-VID-05 | The UI shall show upload progress and processing status, and report failures with a retry. | `[INF]` | W2-05 | I | Should |
| FR-VID-06 | Uploads shall be validated for type and size (limits unresolved). | `[INF]` `[OPEN]` Q-23 | W2-05 | I | Should |
| FR-VID-07 | Video delivery shall use Azure CDN in front of Blob Storage. | `[PDF]` | W4-17 | S | Must |

## 6. Q&A and announcements (QA, ANN)

| ID | Requirement | Tag | Source | Roles | Pri |
|---|---|---|---|---|---|
| FR-QA-01 | Instructors shall respond to student questions in a Q&A section. | `[PDF]` | W2-15 | I | Must |
| FR-QA-02 | Enrolled students shall post questions on a course or lesson. | `[INF]` CON-16 | W2-15 | S | Should |
| FR-ANN-01 | Instructors shall manage (create, edit, delete) course announcements. | `[PDF]` | W2-16 | I | Must |
| FR-ANN-02 | Enrolled students shall see course announcements. | `[INF]` | W2-16 | S | Should |

## 7. Learning experience (LRN)

| ID | Requirement | Tag | Source | Roles | Pri |
|---|---|---|---|---|---|
| FR-LRN-01 | The system shall provide a custom Video.js player with playback controls. | `[PDF]` | W3-01 | S | Must |
| FR-LRN-02 | The system shall track progress automatically and mark lessons completed (threshold unresolved, ≥90% proposed). | `[PDF]` `[OPEN]` Q-17 | W3-02 | S | Must |
| FR-LRN-03 | Each course shall show a progress bar with completion percentage. | `[PDF]` | W3-03 | S | Must |
| FR-LRN-04 | Students shall take notes while watching videos. | `[PDF]` | W3-04 | S | Must |
| FR-LRN-05 | Students shall bookmark lessons for later review. | `[PDF]` | W3-05 | S | Must |
| FR-LRN-06 | Lesson content shall be accessible only to enrolled students, the owning instructor and admins (and preview lessons if adopted). | `[INF]` | W2-08 | S, I, A | Should |
| FR-LRN-07 | The player shall resume from the last position. | `[PROP]` | — | S | Could |
| FR-LRN-08 | Progress changes shall be published through the Observer pattern to subscribers (progress, notifications, completion check). | `[PDF]` | P5 | Sys | Must |
| FR-LRN-09 | The UI shall use Progress.js for progress indicators (meaning of the library unresolved). | `[PDF]` `[OPEN]` Q-14 | T8 | S, I | Must |
| FR-LRN-10 | The system shall deliver a complete learning experience with progress tracking. | `[PDF]` | W3-D1 | S | Must |

## 8. Enrollment, cart and payments (ENR, CART, PAY)

| ID | Requirement | Tag | Source | Roles | Pri |
|---|---|---|---|---|---|
| FR-ENR-01 | Students shall enroll in courses: free courses immediately, paid courses after confirmed payment. | `[PDF]` | H2, W3-09 | S | Must |
| FR-ENR-02 | The system shall store student course enrollments; a student can be enrolled once per course. | `[PDF]` | W1-02 | S | Must |
| FR-CART-01 | Students shall use a shopping cart to purchase multiple courses at once. | `[PDF]` | W3-06 | S | Must |
| FR-CART-02 | The cart shall persist across sessions for logged-in users. | `[INF]` | W3-06 | S | Should |
| FR-CART-03 | The cart shall refuse courses the student already owns and duplicate items. | `[INF]` | W3-06 | S | Should |
| FR-PAY-01 | The system shall process payments securely through Stripe. | `[PDF]` | T5, W3-07 | S | Must |
| FR-PAY-02 | The system shall support coupon codes. | `[PDF]` | W3-08 | S, A | Must |
| FR-PAY-03 | The system shall support promotional discounts. | `[PDF]` | W3-08 | I, A | Must |
| FR-PAY-04 | Prices and discounts shall be calculated through the Strategy pattern. | `[PDF]` | P4, W3-08 | Sys | Must |
| FR-PAY-05 | The system shall support free and paid courses. | `[PDF]` | W3-09 | S, I | Must |
| FR-PAY-06 | Students shall view their purchase history. | `[PDF]` | W3-10 | S | Must |
| FR-PAY-07 | Students shall obtain a receipt for each purchase. | `[PDF]` | W3-10 | S | Must |
| FR-PAY-08 | Enrollment for paid courses shall be created only after server-side payment confirmation (Stripe webhook, signature verified). | `[INF]` | W3-07 | Sys | Should |
| FR-PAY-09 | Failed, cancelled or abandoned payments shall create no enrollment and show a clear message. | `[INF]` | W3-07 | S | Should |
| FR-PAY-10 | Refunds. Unresolved (admin-initiated proposed). | `[OPEN]` Q-05 | — | A | TBD |
| FR-PAY-11 | The system shall deliver a payment system integrated with Stripe. | `[PDF]` | W3-D2 | S | Must |

## 9. Quizzes (QUIZ)

| ID | Requirement | Tag | Source | Roles | Pri |
|---|---|---|---|---|---|
| FR-QUIZ-01 | Instructors shall create quizzes at the end of sections or courses. | `[PDF]` | W3-11 | I | Must |
| FR-QUIZ-02 | Quizzes shall support multiple-choice questions. | `[PDF]` | W3-12 | I, S | Must |
| FR-QUIZ-03 | Quizzes shall support true/false questions. | `[PDF]` | W3-12 | I, S | Must |
| FR-QUIZ-04 | Quizzes shall support fill-in-the-blank questions. | `[PDF]` | W3-12 | I, S | Must |
| FR-QUIZ-05 | Results shall display instantly with explanations. | `[PDF]` | W3-13 | S | Must |
| FR-QUIZ-06 | Each quiz shall have a minimum passing score. | `[PDF]` | W3-14 | I, S | Must |
| FR-QUIZ-07 | The system shall record every quiz attempt (answers, score, pass/fail, time). | `[INF]` | W3-13 | S | Should |
| FR-QUIZ-08 | Retake policy. Unresolved (unlimited retakes proposed). | `[OPEN]` Q-02 | — | S | TBD |
| FR-QUIZ-09 | Fill-in-the-blank matching rule. Unresolved (case-insensitive, trimmed, accepted-answer list proposed). | `[OPEN]` Q-20 | W3-12 | Sys | TBD |
| FR-QUIZ-10 | The system shall deliver a quiz system with multiple question types. | `[PDF]` | W3-D3 | I, S | Must |

## 10. Reviews and ratings (REV)

| ID | Requirement | Tag | Source | Roles | Pri |
|---|---|---|---|---|---|
| FR-REV-01 | Students shall rate a course from 1 to 5 stars. | `[PDF]` | W3-15 | S | Must |
| FR-REV-02 | Students shall submit a written review. | `[PDF]` | W3-16 | S | Must |
| FR-REV-03 | The system shall display the average rating and review count. | `[PDF]` | W3-17 | G, S | Must |
| FR-REV-04 | Users shall mark reviews as helpful (a helpful vote system). | `[PDF]` | W3-18 | S | Must |
| FR-REV-05 | Review eligibility. Unresolved (enrolled with ≥20% progress proposed). | `[OPEN]` Q-03 | W3-15 | S | TBD |
| FR-REV-06 | One review per student per course; the author may edit or delete it; one helpful vote per user per review. | `[INF]` | W3-15..18 | S | Should |
| FR-REV-07 | Admins may remove abusive reviews. | `[PROP]` | — | A | Could |
| FR-REV-08 | The system shall deliver a review and rating system. | `[PDF]` | W3-D4 | S | Must |

## 11. Certificates (CERT)

| ID | Requirement | Tag | Source | Roles | Pri |
|---|---|---|---|---|---|
| FR-CERT-01 | The system shall generate a PDF certificate (iText 7+ in place of iTextSharp, D-02). | `[PDF]` substitution approved | W4-01 | Sys | Must |
| FR-CERT-02 | Certificates shall carry the student name, course title and completion date. | `[PDF]` | W4-02 | S | Must |
| FR-CERT-03 | Each certificate shall have a unique verification code. | `[PDF]` | W4-03 | Sys | Must |
| FR-CERT-04 | A public page shall verify a certificate by its code, without login. | `[PDF]` | W4-04 | G | Must |
| FR-CERT-05 | Students shall share a certificate to LinkedIn (mechanism unresolved). | `[PDF]` `[OPEN]` Q-18 | W4-05 | S | Must |
| FR-CERT-06 | A certificate shall be generated automatically when a student completes a course (completion rule unresolved). | `[PDF]` `[OPEN]` Q-01 | H2, W4-D1 | Sys | Must |
| FR-CERT-07 | Students shall download their certificates from their account. | `[INF]` | W4-01 | S | Should |
| FR-CERT-08 | Admins may revoke a certificate, and verification shall then show it as revoked. | `[PROP]` | — | A | Could |

## 12. Admin (ADM)

| ID | Requirement | Tag | Source | Roles | Pri |
|---|---|---|---|---|---|
| FR-ADM-01 | Admins shall manage users (students and instructors): list, view, deactivate/reactivate. | `[PDF]` | W4-06 | A | Must |
| FR-ADM-02 | Admins shall run a course approval workflow for quality control: review, approve or reject. | `[PDF]` | W4-07 | A | Must |
| FR-ADM-03 | Admins shall manage categories and subcategories. | `[PDF]` | W4-08 | A | Must |
| FR-ADM-04 | Admins shall manage tags (semantics unresolved). | `[PDF]` `[OPEN]` Q-11 | W4-08 | A | Must |
| FR-ADM-05 | Admins shall view sales reports. | `[PDF]` | W4-09 | A | Must |
| FR-ADM-06 | Admins shall view revenue analytics. | `[PDF]` | W4-09 | A | Must |
| FR-ADM-07 | Admins shall manage platform settings and configuration (list unresolved). | `[PDF]` `[OPEN]` Q-12 | W4-10 | A | Must |
| FR-ADM-08 | Each approval decision shall be recorded with admin, time and (for rejection) a reason. | `[INF]` | W4-07 | A | Should |
| FR-ADM-09 | The instructor shall be notified of an approval decision. | `[INF]` | W4-07 | I | Should |
| FR-ADM-10 | The system shall deliver a comprehensive admin dashboard. | `[PDF]` | W4-D2 | A | Must |

## 13. Analytics (ANL) — Chart.js

| ID | Requirement | Tag | Source | Roles | Pri |
|---|---|---|---|---|---|
| FR-ANL-01 | A chart of best-selling courses. | `[PDF]` | W4-11 | A, I | Must |
| FR-ANL-02 | A chart of course completion rates. | `[PDF]` | W4-12 | A, I | Must |
| FR-ANL-03 | A chart of instructor earnings. | `[PDF]` | W4-13 | A, I | Must |
| FR-ANL-04 | A chart of student engagement metrics (metric definitions unresolved: e.g. active learners, lessons per week, watch time). | `[PDF]` `[OPEN]` | W4-14 | A, I | Must |
| FR-ANL-05 | A chart of revenue trends over time. | `[PDF]` | W4-15 | A | Must |
| FR-ANL-06 | Charts shall be rendered with Chart.js. | `[PDF]` | W4-11, T11 | A, I | Must |
| FR-ANL-07 | The system shall deliver advanced analytics and reporting. | `[PDF]` | W4-D3 | A | Must |

## 14. Notifications (NOT)

| ID | Requirement | Tag | Source | Roles | Pri |
|---|---|---|---|---|---|
| FR-NOT-01 | The Observer pattern shall trigger notifications from progress and other domain events. | `[PDF]` | P5 | Sys | Must |
| FR-NOT-02 | Notification channels and triggers. Unresolved (in-app first; list in Q-08). | `[OPEN]` Q-08 | — | all | TBD |

## 15. Deployment (DEP)

| ID | Requirement | Tag | Source | Roles | Pri |
|---|---|---|---|---|---|
| FR-DEP-01 | The system shall be deployed to Azure App Service. | `[PDF]` | W4-16 | Sys | Must |
| FR-DEP-02 | Azure CDN shall be configured for video delivery (SKU to verify, Q-10). | `[PDF]` | W4-17 | Sys | Must |
| FR-DEP-03 | Azure Blob Storage shall be set up for media files. | `[PDF]` | W4-18 | Sys | Must |
| FR-DEP-04 | Performance testing and optimization shall be performed. | `[PDF]` | W4-19 | Sys | Must |
| FR-DEP-05 | Caching strategies shall be implemented. | `[PDF]` | W4-20 | Sys | Must |
| FR-DEP-06 | Full deployment on Azure, with documentation, shall be delivered. | `[PDF]` | W4-D4 | Sys | Must |

Total: 123 requirements. `[PDF]`-sourced requirements are Must and are all in scope; `[INF]` are Should; `[PROP]` are Could; `[OPEN]` items are TBD pending [assumptions-and-questions.md](assumptions-and-questions.md).
