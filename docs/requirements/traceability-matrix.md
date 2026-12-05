# EduHub — Traceability Matrix

Part of the [SRS](SRS.md) package. Every PDF bullet is given a source ID and mapped to requirements, use cases, rules and acceptance criteria.

## A. PDF bullet index → requirements

Source ID scheme: `H` header · `P` design pattern · `T` technology · `Wn-nn` week n bullet · `Wn-Dn` week n deliverable. PDF wording is abbreviated.

### Header, patterns, technology

| Source | PDF statement | FR | NFR | UC |
|---|---|---|---|---|
| H1 | Objective: instructors create and publish courses; students enroll, learn, track progress, earn certificates | all | — | all |
| H2 | Description: Udemy-like; sections and lessons; quizzes; certificates; payment gateway; automated certificate | FR-ENR-01, FR-CERT-06 | — | UC-07, UC-16 |
| P1 | N-Tier Architecture | — | NFR-ARCH-01, 07 | — |
| P2 | Repository Pattern | — | NFR-ARCH-02 | — |
| P3 | Unit of Work Pattern | — | NFR-ARCH-03 | UC-08 |
| P4 | Strategy Pattern (pricing, discounts) | FR-PAY-04 | NFR-ARCH-04 | UC-09 |
| P5 | Observer Pattern (progress, notifications) | FR-LRN-08, FR-NOT-01 | NFR-ARCH-05 | UC-11 |
| P6 | Dependency Injection | — | NFR-ARCH-06, NFR-MAINT-01 | — |
| T1 | ASP.NET Core MVC | — | NFR-TECH-01, 12 | — |
| T2 | Entity Framework Core | — | NFR-TECH-02 | — |
| T3 | ASP.NET Identity | FR-AUTH-02 | NFR-TECH-03, NFR-SEC-03 | UC-04 |
| T4 | Azure Blob Storage | FR-VID-01 | NFR-TECH-04 | UC-20 |
| T5 | Stripe | FR-PAY-01 | NFR-TECH-05 | UC-08 |
| T6 | iTextSharp → iText 7+ (approved) | FR-CERT-01 | NFR-TECH-06, NFR-LIC-01 | UC-16 |
| T7 | Video.js | FR-LRN-01 | NFR-TECH-07 | UC-11 |
| T8 | Progress.js | FR-LRN-09 | NFR-TECH-08 | — |
| T9 | Bootstrap 5 | — | NFR-TECH-09, NFR-USAB-01 | — |
| T10 | Microsoft Azure | FR-DEP-01..03 | NFR-TECH-10 | — |
| T11 | Chart.js (named in W4 Analytics) | FR-ANL-06 | NFR-TECH-11 | UC-27 |

### Week 1

| Source | PDF statement | FR | NFR | UC |
|---|---|---|---|---|
| W1-01 | EduHub.Web / Services / Data layers | — | NFR-ARCH-01, 07, NFR-MAINT-03 | — |
| W1-02 | Database design with EF Core: courses, sections, lessons, categories, instructors, students, enrollments, progress, reviews | FR-COURSE-02, 09, FR-CAT-05, FR-AUTH-05, 06, FR-ENR-02 | NFR-TECH-02 | — |
| W1-03 | Repository implementation | — | NFR-ARCH-02 | — |
| W1-04 | Multi-role system: Student, Instructor, Admin | FR-AUTH-01, 03 | NFR-SEC-04 | UC-04 |
| W1-D1 | Complete N-Tier implementation | — | NFR-ARCH-01 | — |
| W1-D2 | Database with Repository and Unit of Work | — | NFR-ARCH-02, 03 | — |
| W1-D3 | Multi-role authentication system | FR-AUTH-01..04 | NFR-SEC-03 | UC-03, UC-04 |
| W1-D4 | Course browsing: filtering, search, category navigation | FR-CAT-01..04, 09 | — | UC-01 |

### Week 2

| Source | PDF statement | FR | UC |
|---|---|---|---|
| W2-01 | Create courses with descriptions and thumbnails | FR-COURSE-01 | UC-18 |
| W2-02 | Organize content into sections and lessons | FR-COURSE-08 | UC-19 |
| W2-03 | Set pricing, discounts, level | FR-COURSE-03 | UC-18 |
| W2-04 | View enrollment statistics and revenue | FR-COURSE-06 | UC-23 |
| W2-05 | Upload videos to Azure Blob | FR-VID-01, 05, 06 | UC-20 |
| W2-06 | Video processing and compression | FR-VID-02 | UC-20 |
| W2-07 | Automatic thumbnail generation | FR-VID-03 | UC-20 |
| W2-08 | Secure streaming with signed URLs | FR-VID-04, FR-LRN-06 | UC-11 |
| W2-09 | Drag-and-drop interface | FR-BLD-01 | UC-19 |
| W2-10 | Preview before publishing | FR-BLD-02 | UC-21 |
| W2-11 | Save as draft or publish immediately | FR-BLD-03, 04, 06, 07 | UC-21 |
| W2-12 | Bulk upload | FR-BLD-05 | UC-19 |
| W2-13 | Edit and delete courses and content | FR-COURSE-04, 05 | UC-18, UC-31 |
| W2-14 | Detailed enrollment statistics | FR-COURSE-07 | UC-23 |
| W2-15 | Respond to student questions in Q&A | FR-QA-01, 02 | UC-15 |
| W2-16 | Manage course announcements | FR-ANN-01, 02 | UC-22 |
| W2-D1 | Comprehensive instructor dashboard | FR-COURSE-10 | UC-23 |
| W2-D2 | Video upload system with Azure Blob | FR-VID-01..06 | UC-20 |
| W2-D3 | Interactive course builder | FR-BLD-08 | UC-19, UC-21 |
| W2-D4 | Complete content management | FR-COURSE-04, 05, 08 | UC-18, UC-31 |

### Week 3

| Source | PDF statement | FR | UC |
|---|---|---|---|
| W3-01 | Custom Video.js player with controls | FR-LRN-01 | UC-11 |
| W3-02 | Automatic progress tracking, mark lessons completed | FR-LRN-02 | UC-11 |
| W3-03 | Progress bar with completion percentage | FR-LRN-03 | UC-11 |
| W3-04 | Note-taking while watching | FR-LRN-04 | UC-12 |
| W3-05 | Bookmark lessons | FR-LRN-05 | UC-12 |
| W3-06 | Shopping cart for multiple courses | FR-CART-01..03 | UC-06 |
| W3-07 | Stripe integration | FR-PAY-01, 08, 09 | UC-08, UC-30 |
| W3-08 | Coupon codes and promotional discounts (Strategy) | FR-PAY-02, 03, 04 | UC-09 |
| W3-09 | Free and paid courses | FR-PAY-05, FR-ENR-01 | UC-07 |
| W3-10 | Purchase history and receipts | FR-PAY-06, 07 | UC-10 |
| W3-11 | Quizzes at end of sections or courses | FR-QUIZ-01 | UC-29 |
| W3-12 | Question types: multiple choice, true/false, fill-in-the-blank | FR-QUIZ-02, 03, 04, 09 | UC-13, UC-29 |
| W3-13 | Instant results with explanations | FR-QUIZ-05, 07 | UC-13 |
| W3-14 | Minimum passing score | FR-QUIZ-06 | UC-13, UC-29 |
| W3-15 | Rating 1–5 stars | FR-REV-01, 05, 06 | UC-14 |
| W3-16 | Written review | FR-REV-02 | UC-14 |
| W3-17 | Average rating and review count | FR-REV-03, FR-CAT-07 | UC-02, UC-14 |
| W3-18 | Helpful vote on reviews | FR-REV-04 | UC-14 |
| W3-D1 | Complete learning experience with progress | FR-LRN-10 | UC-11 |
| W3-D2 | Payment system with Stripe | FR-PAY-11 | UC-08 |
| W3-D3 | Quiz system with multiple types | FR-QUIZ-10 | UC-13 |
| W3-D4 | Review and rating system | FR-REV-08 | UC-14 |

### Week 4

| Source | PDF statement | FR | UC |
|---|---|---|---|
| W4-01 | PDF certificate generation (iTextSharp → iText 7+) | FR-CERT-01, 07 | UC-16 |
| W4-02 | Name, course title, completion date | FR-CERT-02 | UC-16 |
| W4-03 | Unique verification code | FR-CERT-03 | UC-16 |
| W4-04 | Public verification page | FR-CERT-04 | UC-17 |
| W4-05 | LinkedIn sharing | FR-CERT-05 | UC-17 |
| W4-06 | User management (students and instructors) | FR-ADM-01 | UC-25 |
| W4-07 | Course approval workflow | FR-ADM-02, 08, 09, FR-BLD-04, FR-CAT-06 | UC-24 |
| W4-08 | Category and tag management | FR-ADM-03, 04 | UC-26 |
| W4-09 | Sales reports and revenue analytics | FR-ADM-05, 06 | UC-27 |
| W4-10 | Platform settings and configuration | FR-ADM-07 | UC-28 |
| W4-11 | Chart: best-selling courses | FR-ANL-01, 06 | UC-27 |
| W4-12 | Chart: course completion rates | FR-ANL-02 | UC-27 |
| W4-13 | Chart: instructor earnings | FR-ANL-03 | UC-27 |
| W4-14 | Chart: student engagement metrics | FR-ANL-04 | UC-27 |
| W4-15 | Chart: revenue trends over time | FR-ANL-05 | UC-27 |
| W4-16 | Deploy to Azure App Service | FR-DEP-01 | — |
| W4-17 | Azure CDN for video delivery | FR-DEP-02, FR-VID-07 | — |
| W4-18 | Azure Blob Storage for media | FR-DEP-03 | — |
| W4-19 | Performance testing and optimization | FR-DEP-04 | — |
| W4-20 | Caching strategies | FR-DEP-05 | — |
| W4-D1 | Automated certificate generation system | FR-CERT-06 | UC-16 |
| W4-D2 | Comprehensive admin dashboard | FR-ADM-10 | UC-24..28 |
| W4-D3 | Advanced analytics and reporting | FR-ANL-07 | UC-27 |
| W4-D4 | Full Azure deployment with documentation | FR-DEP-06 | — |
| W4-D5 | Complete project documentation: architecture, setup, user guides | — (NFR-DOC-01..03) | — |

## B. Requirement → rules, use cases, acceptance criteria

Acceptance criterion for requirement X is always `AC-X` in [acceptance-criteria.md](acceptance-criteria.md). Rules are in [business-rules.md](business-rules.md).

| FR group | FRs | Use cases | Business rules |
|---|---|---|---|
| AUTH | FR-AUTH-01..08 | UC-03, 04, 05, 25, 32 | BR-20, 26, 29 |
| CAT | FR-CAT-01..09 | UC-01, 02, 26 | BR-02, 17 |
| COURSE | FR-COURSE-01..10 | UC-18, 23, 31 | BR-03, 05, 20, 22 |
| BLD | FR-BLD-01..08 | UC-19, 21 | BR-01, 03, 04 |
| VID | FR-VID-01..07 | UC-11, 20 | BR-24 |
| QA / ANN | FR-QA-01, 02, FR-ANN-01, 02 | UC-15, 22 | BR-27 |
| LRN | FR-LRN-01..10 | UC-11, 12 | BR-11, 12, 24, 25 |
| ENR / CART | FR-ENR-01, 02, FR-CART-01..03 | UC-06, 07 | BR-08, 10 |
| PAY | FR-PAY-01..11 | UC-08, 09, 10, 30 | BR-05, 06, 07, 09, 10, 21 |
| QUIZ | FR-QUIZ-01..10 | UC-13, 29 | BR-14, 15 |
| REV | FR-REV-01..08 | UC-14 | BR-16, 17 |
| CERT | FR-CERT-01..08 | UC-16, 17 | BR-13, 18, 19 |
| ADM | FR-ADM-01..10 | UC-24..28 | BR-01, 23, 26 |
| ANL | FR-ANL-01..07 | UC-23, 27 | BR-20 |
| NOT | FR-NOT-01, 02 | UC-11, 15, 22, 24 | BR-28 |
| DEP | FR-DEP-01..06 | — | — |

## C. Pattern and technology coverage

| Item | Where required | Verified by |
|---|---|---|
| N-Tier | NFR-ARCH-01 | AC-NFR-ARCH-01 |
| Repository | NFR-ARCH-02 | design review |
| Unit of Work | NFR-ARCH-03, UC-08 | AC-FR-PAY-08 |
| Strategy | NFR-ARCH-04, FR-PAY-04 | AC-FR-PAY-04 |
| Observer | NFR-ARCH-05, FR-LRN-08, FR-NOT-01 | AC-FR-LRN-08 |
| Dependency Injection | NFR-ARCH-06 | design review |
| All 11 listed technologies | SRS §5, NFR-TECH-01..11 | SRS §5 table |

## D. Coverage check

- Every PDF bullet in section A maps to at least one FR or NFR, except W4-D5, which maps to NFR-DOC-01..03.
- Every FR has an `AC-` row in the acceptance criteria and a role entry in the role-permission matrix. Coverage is verified by script, see the delivery notes.
- `[PROP]` items (FR-CAT-08, FR-LRN-07, FR-REV-07, FR-CERT-08, NFR-PERF-04, NFR-USAB-02) are not traced to PDF bullets by design.

## Implementation acceptance supplement, 2026-12-02

This supplements the requirements mapping with evidence from the verified recovery branch. See the [system test report](../testing/test-report.md) and [security audit](../testing/security-audit.md).

| Requirement area | Evidence and status |
| --- | --- |
| FR-LRN, FR-ENR | Private playback, resume, notes, bookmarks, progress and free enrollment work locally. Browser and HTTP coverage. Playback uses reported positions constrained by server time. |
| FR-QUIZ | Section and final authoring, three question types, weighted grading, history, explanations, gates and retries verified in browser and LocalDB. |
| FR-REV-01 through FR-REV-08 | Public reviews, eligibility, ownership, moderation, rating distribution and vote uniqueness verified. |
| FR-CERT-01 through FR-CERT-08 | Snapshot issuance, PDF download and verification verified. LinkedIn destination verified with a configured origin. Non-Latin PDF rendering remains open. |
| FR-ADM-01 through FR-ADM-08 | Course approval lifecycle and account access verified in browser. Category/subcategory creation, tags, transaction/refund display and commission setting implemented. Refunds originate in Stripe Dashboard. |
| FR-ANL-01 through FR-ANL-07 | Charts, filters, cohort measures and CSV verified using deterministic settlements and confirmed refunds. Instructor views retain owner scoping. |
| FR-PAY, NFR-SEC | Test-mode provider evidence and local regressions cover settlement, refunds and replay. Review the security audit for outstanding release controls. |
| FR-DEP, NFR-DEPLOY | Local Release publish and SQL readiness verified. Deployment workflow, configuration and rollback documented. Cloud staging, production media and hosting prerequisites remain open. |

### Graduation media and technology follow-up

| Area | Implementation and compliance |
| --- | --- |
| Week 2 media and curriculum, Prompts 13–14 | The Instructor section picker imports multiple files in order using the existing encoder and Blob adapter. The lesson and ready asset commit together. Single-lesson uploads preserve the previous ready asset on replacement failure. Progress, failure and ready feedback are available. Admin previews and student posters stay behind their existing role and enrollment boundaries. |
| Azure Blob and FFmpeg | Local acceptance uses Azurite, private blobs, FFmpeg, JPEG posters, and H.264 MP4. The system-assigned managed-identity path is registered for the Azure host. Validate it in Azure with the documented permissions and request limits before enabling hosted authoring. |
| T8 and FR-LRN-09 | The original PDF names Progress.js. EduHub uses native HTML progress elements and JavaScript updates instead. This provides semantic, accessible playback, completion and upload indicators without adding Progress.js. It is a documented substitution. |
| Charts, playback and PDF | Chart.js 4.5.1, Video.js 8.23.4 and iText Community 9.5.0 are used. Approved D-02 replaces iTextSharp with iText Community. The library and licensing decision are documented in the handover and deployment guide. |
| Architecture and patterns | The ASP.NET Core MVC, EF Core and Identity solution uses the existing Data, Services and Web projects. Repository and unit of work abstractions, pricing and grade strategies, completion observers and DI remain in use. |
| Figma | Compared the desktop, tablet and mobile Instructor curriculum, Student learning and Admin dashboard frames. Added the missing section upload control and the Admin course review preview without replacing the existing layouts. This is targeted workflow verification. Full screen-by-screen visual parity remains tracked in the acceptance report. |
