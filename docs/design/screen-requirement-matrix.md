# Screen-Requirement Matrix

## Overview

This matrix maps every Figma screen from the design file to approved functional requirements documented in `docs/requirements/functional-requirements.md`.

**Source Documents:**
- Figma File: https://www.figma.com/design/rIcoWLJU7zcDSsrV9ME6Jf/Untitled
- Figma Screen Inventory: `docs/design/figma-screen-inventory.md` (59 unique screens)
- Functional Requirements: `docs/requirements/functional-requirements.md` (123 requirements)

**Last Updated:** 2026-11-27

---

## Coverage Classification

| Classification | Definition |
|----------------|------------|
| **Fully represented** | Screen directly implements the requirement with all necessary UI elements |
| **Partially represented** | Screen addresses the requirement but lacks complete UI coverage (e.g., missing states, actions, or viewports) |
| **Missing** | No screen exists for this requirement |
| **Not applicable to UI** | Backend/system requirement with no direct UI representation |
| **Outside approved scope** | Screen exists in Figma but does not map to any approved requirement |

---

## 1. Public Website Screens → Requirements

### PW-01: Course Directory (1:2)

**Mapped Requirements:**
- FR-CAT-01 ✅ **Fully represented** — Course browsing page exists
- FR-CAT-02 ✅ **Fully represented** — Filter UI present (inferred from layout)
- FR-CAT-03 ✅ **Fully represented** — Search UI present (inferred from layout)
- FR-CAT-04 🟡 **Partially represented** — Category navigation UI present but subcategory drill-down unclear
- FR-CAT-07 🟡 **Partially represented** — Course cards show summary info, but full detail page is separate (PW-04: Course detail)
- FR-CAT-08 ✅ **Fully represented** — Pagination component documented (1:2162)
- FR-REV-03 ✅ **Fully represented** — Average rating display on course cards

**Viewports:** Desktop only (1440×1182)  
**Gap:** Tablet and mobile variants missing

---

### PW-02-04: Landing Page (1:6387, 1:4927, 1:5656)

**Mapped Requirements:**
- FR-CAT-01 🟡 **Partially represented** — Featured courses section
- FR-CAT-09 ✅ **Fully represented** — Sample courses displayed for demonstration

**Viewports:** Desktop (1440×6311), Tablet (834×9284), Mobile (390×11595) ✅ Complete responsive set  
**Coverage:** Marketing/promotional content, not direct requirement mapping

---

### PW-05-07: About & Contact (1:7116, 1:7318, 1:7521)

**Mapped Requirements:**
- None — Informational/marketing content

**Viewports:** Desktop, Tablet, Mobile ✅ Complete responsive set  
**Classification:** Outside direct functional requirements but standard for public websites

---

### PW-08-10: Pricing and Subscription (1:2470, 27:2, 27:201)

**Mapped Requirements:**
- None directly mapped

**Viewports:** Desktop, Tablet, Mobile ✅ Complete responsive set  
**Classification:** ⚠️ **Outside approved scope** — No subscription/pricing tier requirements in FR. PDF references individual course pricing (FR-COURSE-03, FR-PAY-05) but not subscription plans.

---

### PW-11-13: Public Credential Verification (1:4795, 25:2, 25:135)

**Mapped Requirements:**
- FR-CERT-04 ✅ **Fully represented** — Public verification page without login
- FR-CERT-03 ✅ **Fully represented** — Verification by unique code

**Viewports:** Desktop, Tablet, Mobile ✅ Complete responsive set

---

## 2. Authentication Screens → Requirements

### AU-01-03: Sign In (1:988, 6:512, 6:665)

**Mapped Requirements:**
- FR-AUTH-02 ✅ **Fully represented** — Login form with ASP.NET Identity
- FR-AUTH-04 ✅ **Fully represented** — Log in action

**Viewports:** Desktop (1440×1024), Tablet (768×1740), Mobile (390×1577) ✅ Complete responsive set

---

### AU-04-06: Create Account (6:2, 6:171, 6:340)

**Mapped Requirements:**
- FR-AUTH-02 ✅ **Fully represented** — Registration form
- FR-AUTH-04 ✅ **Fully represented** — Registration action
- FR-AUTH-01 🟡 **Partially represented** — Role selection unclear (Student/Instructor/Admin)

**Viewports:** Desktop, Tablet, Mobile ✅ Complete responsive set  
**Gap:** Role selection mechanism not visible in design

---

### AU-07-09: Email Verification (1:610, 7:2, 7:67)

**Mapped Requirements:**
- None directly — Email verification flow inferred from FR-AUTH-04 but not explicitly stated

**Viewports:** Desktop, Tablet, Mobile ✅ Complete responsive set  
**Classification:** Standard authentication pattern, supports FR-AUTH-02 (Identity)

---

### AU-10-12: Verified & Onboarding (1:546, 8:2, 8:67)

**Mapped Requirements:**
- FR-AUTH-05 🟡 **Partially represented** — Student profile/preferences setup
- FR-AUTH-06 🟡 **Partially represented** — Instructor profile setup (if onboarding covers both roles)

**Viewports:** Desktop, Tablet, Mobile ✅ Complete responsive set

---

### AU-13-15: Password Recovery (1:767, 8:132, 8:186)

**Mapped Requirements:**
- FR-AUTH-04 ✅ **Fully represented** — Password reset action

**Viewports:** Desktop, Tablet, Mobile ✅ Complete responsive set

---

### AU-16-18: Reset Password (1:674, 9:2, 9:96)

**Mapped Requirements:**
- FR-AUTH-04 ✅ **Fully represented** — Password reset form

**Viewports:** Desktop, Tablet, Mobile ✅ Complete responsive set

---

## 3. Student Workspace Screens → Requirements

### SW-01: Student Dashboard (1:306)

**Mapped Requirements:**
- FR-ENR-02 🟡 **Partially represented** — Enrolled courses visible
- FR-LRN-03 🟡 **Partially represented** — Progress indicators for enrolled courses
- FR-CERT-07 🟡 **Partially represented** — Access to certificates (if dashboard links to them)

**Viewports:** Desktop only (1440×1039)  
**Gap:** Tablet and mobile variants missing

---

### SW-02: Student Grades and Submissions (1:1752)

**Mapped Requirements:**
- FR-QUIZ-07 ✅ **Fully represented** — Quiz attempts/scores displayed
- FR-QUIZ-05 🟡 **Partially represented** — Results display (if this screen shows quiz feedback)

**Viewports:** Desktop only (1440×1290)  
**Gap:** Tablet and mobile variants missing  
**Note:** "Submissions" suggests assignment workflow, which is **outside approved scope** (FR specifies quiz system, not assignments)

---

### SW-03: My Certificates Archive (1:4150)

**Mapped Requirements:**
- FR-CERT-07 ✅ **Fully represented** — Certificate archive view
- FR-CERT-02 🟡 **Partially represented** — Certificate details visible
- FR-CERT-05 🟡 **Partially represented** — Share to LinkedIn (if UI includes share button)

**Viewports:** Desktop only (1440×1118)  
**Gap:** Tablet and mobile variants missing

---

### SW-04: Course Detail and Video Player (1:2191)

**Mapped Requirements:**
- FR-CAT-07 ✅ **Fully represented** — Course detail page with description, curriculum, instructor, price, rating
- FR-LRN-01 🟡 **Partially represented** — Video player present (if this screen includes player)
- FR-ENR-01 🟡 **Partially represented** — Enroll action (if enroll button present)

**Viewports:** Desktop only (1440×1114)  
**Gap:** Tablet and mobile variants missing

---

### SW-05-07: Course Player (33:2, 33:472, 33:907)

**Mapped Requirements:**
- FR-LRN-01 ✅ **Fully represented** — Custom Video.js player with controls
- FR-LRN-02 ✅ **Fully represented** — Progress tracking (auto-mark completed)
- FR-LRN-03 ✅ **Fully represented** — Progress bar visible
- FR-LRN-04 🟡 **Partially represented** — Notes feature (UI unclear)
- FR-LRN-05 🟡 **Partially represented** — Bookmark feature (UI unclear)
- FR-LRN-06 ✅ **Fully represented** — Access control (enrolled students only)
- FR-LRN-07 🟡 **Partially represented** — Resume from last position (feature unclear)
- FR-COURSE-08 ✅ **Fully represented** — Curriculum sidebar shows sections/lessons
- FR-COURSE-09 ✅ **Fully represented** — Lessons with video and duration

**Viewports:** Desktop (1440×1804), Tablet (834×2736), Mobile (390×3391) ✅ Complete responsive set  
**Best Coverage:** This is the most comprehensively designed student feature

---

### SW-08: Course Discussion and Q&A (1:3226)

**Mapped Requirements:**
- FR-QA-01 ✅ **Fully represented** — Q&A section for instructor responses
- FR-QA-02 ✅ **Fully represented** — Student question posting
- FR-ANN-02 🟡 **Partially represented** — Announcements visible (if integrated in this view)

**Viewports:** Desktop only (1440×1196)  
**Gap:** Tablet and mobile variants missing

---

### SW-09: Question Detail and Answers (1:3035)

**Mapped Requirements:**
- FR-QA-01 ✅ **Fully represented** — Detailed Q&A thread view
- FR-QA-02 ✅ **Fully represented** — Answer/reply interface

**Viewports:** Desktop only (1440×1616)  
**Gap:** Tablet and mobile variants missing

---

### SW-10: Live Class Hub (1:2668)

**Mapped Requirements:**
- None — ⚠️ **Outside approved scope**

**Classification:** Live classes/sessions are not in the approved FR (which focuses on video-on-demand courses)  
**Viewports:** Desktop only (1440×1235)

---

### SW-11-13: User Profile and Account Settings (1:2858, 30:2, 30:180)

**Mapped Requirements:**
- FR-AUTH-05 ✅ **Fully represented** — Student profile with preferences
- FR-AUTH-06 🟡 **Partially represented** — Instructor profile (if screen supports both roles)
- FR-PAY-06 🟡 **Partially represented** — Purchase history (if accessible from profile)

**Viewports:** Desktop, Tablet, Mobile ✅ Complete responsive set

---

### SW-14: Course Completion and Certificate (1:4619)

**Mapped Requirements:**
- FR-CERT-01 ✅ **Fully represented** — Certificate display
- FR-CERT-02 ✅ **Fully represented** — Certificate details (name, course, date)
- FR-CERT-05 🟡 **Partially represented** — LinkedIn share (if UI present)
- FR-CERT-06 ✅ **Fully represented** — Auto-generated on completion
- FR-CERT-07 ✅ **Fully represented** — Download certificate

**Viewports:** Desktop only (1440×1080)  
**Gap:** Tablet and mobile variants missing

---

## 4. Instructor Workspace Screens → Requirements

### IW-01: Instructor Workspace (Not Designed)

**Mapped Requirements:**
- FR-COURSE-01 ❌ **Missing** — Create course UI
- FR-COURSE-02 ❌ **Missing** — Course metadata form
- FR-COURSE-03 ❌ **Missing** — Pricing/discount/level settings
- FR-COURSE-04 ❌ **Missing** — Edit course UI
- FR-COURSE-05 ❌ **Missing** — Delete course action
- FR-COURSE-06 ❌ **Missing** — Enrollment statistics dashboard
- FR-COURSE-07 ❌ **Missing** — Detailed enrollment analytics
- FR-COURSE-08 ❌ **Missing** — Section/lesson organization UI
- FR-COURSE-10 ❌ **Missing** — Comprehensive instructor dashboard
- FR-BLD-01 ❌ **Missing** — Drag-and-drop course builder
- FR-BLD-02 ❌ **Missing** — Course preview
- FR-BLD-03 ❌ **Missing** — Save as draft
- FR-BLD-04 ❌ **Missing** — Publish/submit for approval
- FR-BLD-05 ❌ **Missing** — Bulk video upload
- FR-BLD-08 ❌ **Missing** — Interactive course builder
- FR-VID-01 ❌ **Missing** — Video upload UI
- FR-VID-05 ❌ **Missing** — Upload progress/status display
- FR-QA-01 ❌ **Missing** — Instructor Q&A management
- FR-ANN-01 ❌ **Missing** — Announcement management
- FR-QUIZ-01 ❌ **Missing** — Quiz creation UI
- FR-QUIZ-02-04 ❌ **Missing** — Question type authoring
- FR-QUIZ-06 ❌ **Missing** — Passing score configuration
- FR-ANL-01 ❌ **Missing** — Best-selling courses chart
- FR-ANL-02 ❌ **Missing** — Completion rates chart
- FR-ANL-03 ❌ **Missing** — Instructor earnings chart
- FR-ANL-04 ❌ **Missing** — Engagement metrics chart

**Classification:** 🔴 **Critical Gap** — Entire instructor workspace missing from Figma  
**Impact:** 26+ Must/Should requirements have no UI representation  
**Viewports:** None

---

## 5. Admin Workspace Screens → Requirements

### AW-01: System Admin Dashboard (1:1413)

**Mapped Requirements:**
- FR-ADM-01 🟡 **Partially represented** — User management (list/view/deactivate)
- FR-ADM-02 🟡 **Partially represented** — Course approval workflow
- FR-ADM-03 🟡 **Partially represented** — Category/subcategory management
- FR-ADM-04 🟡 **Partially represented** — Tag management
- FR-ADM-05 🟡 **Partially represented** — Sales reports
- FR-ADM-06 🟡 **Partially represented** — Revenue analytics
- FR-ADM-07 🟡 **Partially represented** — Platform settings
- FR-ADM-10 ✅ **Fully represented** — Comprehensive admin dashboard exists
- FR-ANL-01 🟡 **Partially represented** — Best-selling courses chart
- FR-ANL-05 🟡 **Partially represented** — Revenue trends chart
- FR-ANL-06 🟡 **Partially represented** — Chart.js charts
- FR-ANL-07 🟡 **Partially represented** — Advanced analytics

**Viewports:** Desktop only (1440×1080)  
**Gap:** Tablet and mobile variants missing  
**Note:** Single screen suggests dashboard overview; detailed management screens (user detail, course approval UI, category CRUD, etc.) are missing

---

## 6. Enrollment & Payment Flow Screens → Requirements

### EP-01-03: Enrollment · Select Courses (1:3804, 28:334, 28:518)

**Mapped Requirements:**
- FR-CART-01 ✅ **Fully represented** — Shopping cart for multiple courses
- FR-CART-02 ✅ **Fully represented** — Cart persistence (inferred from multi-step flow)
- FR-CART-03 🟡 **Partially represented** — Duplicate/ownership validation (backend logic, UI unclear)
- FR-ENR-01 🟡 **Partially represented** — Enrollment initiation

**Viewports:** Desktop, Tablet, Mobile ✅ Complete responsive set

---

### EP-04-06: Enrollment · Personal Info (1:3987, 28:2, 28:166)

**Mapped Requirements:**
- FR-AUTH-05 🟡 **Partially represented** — Profile info collection (if student creates profile during enrollment)

**Viewports:** Desktop, Tablet, Mobile ✅ Complete responsive set  
**Classification:** Step 2 of enrollment flow

---

### EP-07-09: Enrollment · Payment Method (1:3626, 29:2, 29:181)

**Mapped Requirements:**
- FR-PAY-01 ✅ **Fully represented** — Stripe payment integration
- FR-PAY-02 🟡 **Partially represented** — Coupon code entry (if UI present)
- FR-PAY-03 🟡 **Partially represented** — Promotional discount display
- FR-PAY-05 ✅ **Fully represented** — Free vs. paid course handling
- FR-PAY-11 ✅ **Fully represented** — Payment system UI

**Viewports:** Desktop, Tablet, Mobile ✅ Complete responsive set

---

### EP-10-12: Enrollment · Confirmation (1:3455, 29:366, 29:538)

**Mapped Requirements:**
- FR-ENR-01 ✅ **Fully represented** — Enrollment confirmation
- FR-PAY-07 ✅ **Fully represented** — Receipt display
- FR-PAY-09 🟡 **Partially represented** — Failed payment handling (if error state designed)

**Viewports:** Desktop, Tablet, Mobile ✅ Complete responsive set

---

## 7. Assignment Portal Screens → Requirements

### AP-01: Assignment Portal (1:1140)

**Mapped Requirements:**
- None — ⚠️ **Outside approved scope**

**Classification:** Assignment submission/grading workflow is NOT in approved FR. FR specifies quiz system (FR-QUIZ-01 through FR-QUIZ-10), not assignments.  
**Viewports:** Desktop only (1440×1202)  
**Note:** "Student grades and submissions" (SW-02) also suggests assignment workflow. This feature requires scope approval before implementation.

---

## Requirement Coverage Summary

### Requirements with Full/Partial UI Representation

| Category | Total FR | Fully Rep | Partially Rep | Missing | Not UI | Coverage % |
|----------|----------|-----------|---------------|---------|--------|------------|
| AUTH | 8 | 5 | 3 | 0 | 0 | 100% |
| CAT | 9 | 5 | 3 | 0 | 1 | 89% |
| COURSE | 10 | 2 | 1 | 7 | 0 | 30% |
| BLD | 8 | 0 | 0 | 8 | 0 | 0% |
| VID | 7 | 1 | 1 | 2 | 3 | 29% |
| QA/ANN | 4 | 3 | 1 | 0 | 0 | 100% |
| LRN | 10 | 7 | 3 | 0 | 0 | 100% |
| ENR/CART/PAY | 20 | 8 | 9 | 0 | 3 | 85% |
| QUIZ | 10 | 1 | 1 | 7 | 1 | 20% |
| REV | 8 | 2 | 1 | 4 | 1 | 38% |
| CERT | 8 | 7 | 1 | 0 | 0 | 100% |
| ADM | 10 | 1 | 11 | 0 | 0 | 100% (dashboard only) |
| ANL | 7 | 0 | 6 | 0 | 1 | 86% |
| NOT | 2 | 0 | 0 | 0 | 2 | N/A |
| DEP | 6 | 0 | 0 | 0 | 6 | N/A |
| **Total** | **127** | **42** | **41** | **28** | **18** | **65% UI-applicable covered** |

---

## Critical Gaps

### 1. Instructor Workspace (Complete Absence)

**Missing Requirements:** 26+ Must/Should requirements  
**Missing Screens:**
- Instructor dashboard
- Course creation wizard
- Course builder with drag-and-drop
- Video upload interface with progress
- Section/lesson management
- Draft/publish workflow
- Preview mode
- Quiz authoring interface (all question types)
- Q&A management panel
- Announcement management
- Enrollment analytics with Chart.js
- Earnings dashboard

**Impact:** Cannot implement core instructor functionality without designing these screens  
**Priority:** 🔴 **Highest** — Blocks Week 2 deliverables (W2-D1, W2-D3)

---

### 2. Quiz System (Authoring and Taking)

**Missing Requirements:**
- FR-QUIZ-01: Quiz creation UI (instructor)
- FR-QUIZ-02-04: Question type authoring (multiple-choice, true/false, fill-in-blank)
- FR-QUIZ-06: Passing score configuration
- Quiz-taking interface for students (all question types)
- FR-QUIZ-05: Instant results with explanations

**Current Coverage:** Only quiz results/grades table (SW-02)  
**Impact:** Cannot implement quiz system (W3-D3)  
**Priority:** 🔴 **High** — Must requirement

---

### 3. Admin Detailed Workflows

**Missing Screens:**
- User management detail (view user, deactivate/reactivate actions)
- Course approval UI (review submission, approve/reject with reason)
- Category/subcategory CRUD interface
- Tag management interface
- Sales report detail views
- Platform settings/configuration pages

**Current Coverage:** Dashboard overview only (AW-01)  
**Impact:** Admin can see summaries but cannot perform management actions  
**Priority:** 🟡 **Medium** — Must requirements but can start with dashboard

---

### 4. Review System (Student Interaction)

**Missing Requirements:**
- FR-REV-01: Rating submission UI (1-5 stars)
- FR-REV-02: Written review submission form
- FR-REV-04: Helpful vote UI
- FR-REV-06: Edit/delete own review

**Current Coverage:** Average rating display on course cards (PW-01)  
**Impact:** Cannot implement review submission (W3-D4)  
**Priority:** 🟡 **Medium** — Must requirement

---

### 5. Responsive Gaps

**Screens with Desktop Only (No Tablet/Mobile):**
- Student dashboard (SW-01)
- Grades and submissions (SW-02)
- Certificates archive (SW-03)
- Course detail (SW-04)
- Course discussion (SW-08)
- Question detail (SW-09)
- Live class hub (SW-10)
- Course completion (SW-14)
- Admin dashboard (AW-01)
- Assignment portal (AP-01)

**Impact:** 10 screens lack responsive variants (43% of non-auth screens)  
**Priority:** 🟡 **Medium** — CLAUDE.md requires desktop/tablet/mobile support

---

## Out-of-Scope Features in Figma

### 1. Pricing and Subscription Plans (PW-08-10)

**Status:** ⚠️ **Outside approved scope**  
**Rationale:** FR specifies individual course pricing (FR-COURSE-03, FR-PAY-05) but no subscription/pricing tier requirements  
**Decision Required:** Clarify if subscription model is in scope or remove from Figma

---

### 2. Live Class Hub (SW-10)

**Status:** ⚠️ **Outside approved scope**  
**Rationale:** FR focuses on video-on-demand courses, no live/synchronous class requirements  
**Decision Required:** Clarify if live classes are in scope or remove from Figma

---

### 3. Assignment Portal (AP-01, SW-02 "Submissions")

**Status:** ⚠️ **Outside approved scope**  
**Rationale:** FR specifies quiz system (FR-QUIZ-01..10), not assignment submission/grading workflow  
**Decision Required:** Clarify if assignments are in scope or remove from Figma  
**Note:** "Grades and submissions" screen (SW-02) suggests assignment workflow but may be intended for quiz results only

---

## Requirements Without UI Representation (By Design)

### Backend/System Requirements (Not Applicable to UI)

- FR-AUTH-02: ASP.NET Identity (backend auth)
- FR-AUTH-03: Server-side permission enforcement
- FR-AUTH-08: First admin seed from configuration
- FR-CAT-06: Published-only course visibility (business logic)
- FR-CAT-09: Seeded sample courses (data seed)
- FR-VID-02: FFmpeg video processing (background job)
- FR-VID-03: Auto thumbnail generation (background job)
- FR-VID-04: Signed URL generation (backend security)
- FR-VID-07: Azure CDN configuration (infrastructure)
- FR-LRN-06: Enrollment-based access control (authorization)
- FR-LRN-08: Observer pattern for progress events (architecture)
- FR-PAY-04: Strategy pattern for pricing (architecture)
- FR-PAY-08: Webhook signature verification (backend security)
- FR-NOT-01: Observer pattern for notifications (architecture)
- FR-DEP-01..06: Azure deployment (infrastructure)

**Total:** 18 requirements are backend/infrastructure concerns with no direct UI

---

## Recommendations

### Immediate (Before Implementation)

1. **Design Instructor Workspace** — 26+ missing requirements, blocks Week 2 deliverables
   - Instructor dashboard overview
   - Course builder with drag-and-drop
   - Video upload interface
   - Quiz authoring UI
   - Analytics charts (Chart.js)

2. **Design Quiz System** — Both authoring (instructor) and taking (student) interfaces
   - Question type authoring forms
   - Quiz-taking interface with instant results
   - Passing score configuration

3. **Clarify Out-of-Scope Features** — Decide before implementation
   - Subscription/pricing plans (PW-08-10)
   - Live classes (SW-10)
   - Assignment portal (AP-01, SW-02)

### Short Term (Before Development Sprint)

4. **Design Admin Detail Workflows** — Expand single dashboard into actionable management screens
   - User management CRUD
   - Course approval workflow UI
   - Category/tag management

5. **Design Review Submission UI** — Student rating/review form and helpful vote interaction

6. **Add Responsive Variants** — 10 screens need tablet/mobile designs per CLAUDE.md requirements

### Medium Term (Before Beta)

7. **Design Missing States** — Error, loading, empty, success states for all screens
8. **Document Interaction Patterns** — Hover, focus, disabled, validation states
9. **Design Email Templates** — Notifications mentioned in FR-NOT-02 (unresolved triggers)

---

## Traceability Notes

- **Source Requirements:** `docs/requirements/functional-requirements.md` (123 requirements)
- **Source Screen Inventory:** `docs/design/figma-screen-inventory.md` (59 unique screens)
- **Mapping Methodology:** Manual review of screen names, documented components, and requirement descriptions
- **Assumptions:**
  - Screen layouts inferred from screen inventory component counts and names
  - Partial representation assigned when screen exists but missing states/actions/responsive variants
  - Backend/system requirements classified as "Not applicable to UI"

---

## Change Log

| Date | Change | Author |
|------|--------|--------|
| 2026-11-27 | Initial matrix creation | Claude Code |

---

## Next Steps

1. **Prioritize gap closure** — Focus on Instructor workspace (critical blocker)
2. **Validate out-of-scope features** — Confirm with stakeholders if subscription, live classes, assignments are in scope
3. **Update Figma designs** — Add missing screens based on this matrix
4. **Synchronize with implementation plan** — Ensure development tasks reference both requirements and confirmed screen designs
5. **Review with design team** — Validate mapping accuracy and design approach for missing screens
