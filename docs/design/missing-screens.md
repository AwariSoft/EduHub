# Missing Screens Documentation

## Overview

This document identifies missing UI screens required to implement all approved functional requirements. Each missing screen is documented with its related requirements, priority, target roles, proposed layout structure, and reusable components from the established design system.

**Source Documents:**
- Screen-Requirement Matrix: `docs/design/screen-requirement-matrix.md`
- Functional Requirements: `docs/requirements/functional-requirements.md`
- Component Library: `docs/design/component-library.md`
- Screen Inventory: `docs/design/figma-screen-inventory.md`

**Design Language:** Follow established EduHub design tokens (8px border radius, Inter font, #5B50E8 primary color) and Bootstrap 5 implementation patterns.

**Last Updated:** 2026-11-27

---

## Priority Classification

| Priority | Definition | Action Timeline |
|----------|------------|-----------------|
| **P0 — Critical** | Blocks Must requirements, missing entire feature area | Design immediately |
| **P1 — High** | Must requirement with partial coverage, missing key interactions | Design before implementation |
| **P2 — Medium** | Should requirement or missing responsive variants | Design during sprint |
| **P3 — Low** | Could requirement or nice-to-have states | Design as capacity allows |

---

## Table of Contents

1. [Public Website Screens](#1-public-website-screens)
2. [Authentication Screens](#2-authentication-screens)
3. [Student Workspace Screens](#3-student-workspace-screens)
4. [Instructor Workspace Screens](#4-instructor-workspace-screens-critical-gap)
5. [Admin Workspace Screens](#5-admin-workspace-screens)
6. [Dialogs and Modals](#6-dialogs-and-modals)
7. [Responsive Viewport Gaps](#7-responsive-viewport-gaps)
8. [State Variations](#8-state-variations)

---

## 1. Public Website Screens

### PW-NEW-01: Course Detail Page (Unauthenticated)

**Status:** Partially exists (SW-04 is for enrolled students)  
**Priority:** P1 — High  
**Related Requirements:**
- FR-CAT-07: Course detail page with description, curriculum, instructor, price, rating, review count

**Target Roles:** Guest (G), Student (S) — before enrollment

**Gap Analysis:**  
Current design (SW-04: 1:2191) appears to show enrolled student view with video player. Need public-facing course detail page for browsing users.

**Proposed Layout:**

```
┌─────────────────────────────────────────────────────────┐
│ Public Header (Primary Nav)                            │
├─────────────────────────────────────────────────────────┤
│ Course Hero Section                                     │
│ ┌─────────────────────┐  ┌───────────────────────────┐ │
│ │ Course Thumbnail    │  │ Course Title (H1)         │ │
│ │ or Preview Video    │  │ Instructor Name (link)    │ │
│ │                     │  │ ⭐⭐⭐⭐⭐ 4.5 (1,234)      │ │
│ │                     │  │ 12,345 students enrolled  │ │
│ │                     │  │ Last updated: Nov 2026    │ │
│ └─────────────────────┘  │                           │ │
│                          │ Price Card (sticky)       │ │
│                          │ ┌─────────────────────┐   │ │
│                          │ │ $49.99              │   │ │
│                          │ │ [Add to Cart]       │   │ │
│                          │ │ [Buy Now]           │   │ │
│                          │ │ 30-day guarantee    │   │ │
│                          │ └─────────────────────┘   │ │
│                          └───────────────────────────┘ │
├─────────────────────────────────────────────────────────┤
│ Tab Navigation: [Overview] [Curriculum] [Reviews]       │
├─────────────────────────────────────────────────────────┤
│ Overview Tab:                                           │
│ ┌─────────────────────────────────────────────────────┐ │
│ │ What You'll Learn (bullets)                         │ │
│ │ Course Description (rich text)                      │ │
│ │ Requirements                                        │ │
│ │ Course Level: Beginner/Intermediate/Advanced        │ │
│ │ Duration: 10 hours                                  │ │
│ └─────────────────────────────────────────────────────┘ │
│                                                         │
│ Curriculum Tab:                                         │
│ ┌─────────────────────────────────────────────────────┐ │
│ │ Section 1: Introduction (3 lessons, 45 min)         │ │
│ │   • Lesson 1: Welcome (5:30) [Preview]              │ │
│ │   • Lesson 2: Setup (12:15) 🔒                      │ │
│ │   • Lesson 3: First Steps (27:45) 🔒                │ │
│ │ Section 2: Advanced Topics (5 lessons, 2 hours)     │ │
│ │   • Lesson 1: ... 🔒                                │ │
│ └─────────────────────────────────────────────────────┘ │
│                                                         │
│ Reviews Tab:                                            │
│ ┌─────────────────────────────────────────────────────┐ │
│ │ Filter: [All] [5★] [4★] [3★] [2★] [1★]             │ │
│ │                                                     │ │
│ │ Review Card 1                                       │ │
│ │ ⭐⭐⭐⭐⭐ Student Name · 2 days ago                  │ │
│ │ "Great course! Really helped me understand..."      │ │
│ │ 👍 Helpful (45) | Report                            │ │
│ │                                                     │ │
│ │ Review Card 2                                       │ │
│ │ ...                                                 │ │
│ └─────────────────────────────────────────────────────┘ │
│                                                         │
│ Instructor Section                                      │
│ ┌─────────────────────────────────────────────────────┐ │
│ │ [Avatar] Instructor Name                            │ │
│ │ Title/Bio                                           │ │
│ │ ⭐ 4.8 Instructor Rating · 50K students             │ │
│ └─────────────────────────────────────────────────────┘ │
│                                                         │
│ Related Courses Section                                 │
│ [Course Card] [Course Card] [Course Card]               │
└─────────────────────────────────────────────────────────┘
│ Footer                                                  │
└─────────────────────────────────────────────────────────┘
```

**Reusable Components:**
- Public Header (`_PublicHeader.cshtml`)
- Course Card (`_CourseCard.cshtml`) for related courses
- Review Card (new: `_ReviewCard.cshtml`)
- Primary Button (`btn-primary`) for Add to Cart / Buy Now
- Badge (`badge`) for course level
- Star Rating (`_StarRating.cshtml`)
- Footer (`_Footer.cshtml`)

**Viewports Required:** Desktop, Tablet, Mobile

**Key Interactions:**
- Preview lesson video playback (modal or inline)
- Add to cart action
- Buy now (direct checkout)
- Expandable curriculum sections
- Review filtering and helpful voting (if logged in)

---

### PW-NEW-02: Course Directory Responsive (Tablet/Mobile)

**Status:** Desktop only (1:2)  
**Priority:** P2 — Medium  
**Related Requirements:**
- FR-CAT-01, FR-CAT-02, FR-CAT-03, FR-CAT-04, FR-CAT-08

**Target Roles:** Guest (G), Student (S)

**Gap Analysis:**  
Course directory exists for desktop (1440×1182) but lacks tablet and mobile variants.

**Proposed Layout (Mobile):**

```
┌─────────────────────┐
│ ☰ [Search Icon]     │
├─────────────────────┤
│ [Search Bar]        │
│ [Filters ▾]         │
├─────────────────────┤
│ Course Card (Full)  │
│ ┌─────────────────┐ │
│ │ [Image]         │ │
│ │ Title           │ │
│ │ Instructor      │ │
│ │ ⭐ 4.5 (120)    │ │
│ │ $49.99          │ │
│ └─────────────────┘ │
│                     │
│ Course Card (Full)  │
│ ┌─────────────────┐ │
│ │ ...             │ │
│ └─────────────────┘ │
│                     │
│ [Load More]         │
└─────────────────────┘
```

**Responsive Behavior:**
- Filters collapse to drawer/offcanvas (open from button)
- Course cards stack vertically (single column)
- Search becomes sticky on scroll
- Infinite scroll or "Load More" button for pagination

**Reusable Components:**
- Mobile header with hamburger menu
- Filter Panel (offcanvas variant)
- Course Card (mobile layout)
- Loading Spinner

**Viewports Required:** Tablet (768-834px), Mobile (390px)

---

## 2. Authentication Screens

### AU-NEW-01: Role Selection During Registration

**Status:** Missing  
**Priority:** P1 — High  
**Related Requirements:**
- FR-AUTH-01: System shall support Student, Instructor, Admin roles
- FR-AUTH-07: Define how user becomes Instructor (admin approval proposed)

**Target Roles:** Guest (G) → Student (S) or Instructor (I)

**Gap Analysis:**  
Current Create Account screens (AU-04-06) don't show role selection. Need to determine if user selects role during registration or after.

**Proposed Layout (Option A: During Onboarding):**

```
┌─────────────────────────────────────────────┐
│ Brand Canvas (Left) │ Auth Card (Right)    │
│                     │                      │
│                     │ Choose Your Path     │
│                     │                      │
│                     │ ┌─────────────────┐  │
│                     │ │ [Icon] Student  │  │
│                     │ │ Learn at your   │  │
│                     │ │ own pace        │  │
│                     │ │ [Select]        │  │
│                     │ └─────────────────┘  │
│                     │                      │
│                     │ ┌─────────────────┐  │
│                     │ │ [Icon] Instructor│ │
│                     │ │ Share your      │  │
│                     │ │ knowledge       │  │
│                     │ │ [Select]        │  │
│                     │ └─────────────────┘  │
│                     │                      │
│                     │ Note: Instructor    │
│                     │ accounts require    │
│                     │ admin approval      │
└─────────────────────────────────────────────┘
```

**Proposed Layout (Option B: Post-Registration):**

Add role selection as step in Verified & Onboarding flow (AU-10-12).

**Reusable Components:**
- Auth Card Container (`_AuthCard.cshtml`)
- Brand Canvas (`_AuthBrandCanvas.cshtml`)
- Primary Button (`btn-primary`)

**Viewports Required:** Desktop, Tablet, Mobile

**Decision Required:** Confirm role selection workflow with stakeholders (Q-07 in assumptions-and-questions.md)

---

## 3. Student Workspace Screens

### SW-NEW-01: Student Dashboard Responsive (Tablet/Mobile)

**Status:** Desktop only (1:306)  
**Priority:** P2 — Medium  
**Related Requirements:**
- FR-ENR-02, FR-LRN-03, FR-CERT-07

**Target Roles:** Student (S)

**Proposed Mobile Layout:**

```
┌──────────────────────┐
│ ☰ [Profile Icon]     │
├──────────────────────┤
│ Welcome, [Name]!     │
├──────────────────────┤
│ Continue Learning    │
│ ┌──────────────────┐ │
│ │ Course Card      │ │
│ │ [Thumbnail]      │ │
│ │ Course Title     │ │
│ │ [Progress: 45%]  │ │
│ │ [Continue]       │ │
│ └──────────────────┘ │
├──────────────────────┤
│ My Courses (3)       │
│ [All] [In Progress]  │
│ [Completed]          │
│                      │
│ ┌──────────────────┐ │
│ │ Course Card      │ │
│ └──────────────────┘ │
│ ┌──────────────────┐ │
│ │ Course Card      │ │
│ └──────────────────┘ │
├──────────────────────┤
│ Certificates (2)     │
│ [View All →]         │
└──────────────────────┘
```

**Responsive Behavior:**
- Sidebar collapses to hamburger menu
- Dashboard widgets stack vertically
- Course cards full-width, single column
- Stats summary moves to top

**Reusable Components:**
- Mobile Navigation Drawer
- Dashboard Widget Cards
- Course Card (mobile layout)
- Progress Bar

**Viewports Required:** Tablet (768-834px), Mobile (390px)

---

### SW-NEW-02: Review Submission Form

**Status:** Missing  
**Priority:** P1 — High  
**Related Requirements:**
- FR-REV-01: Rate course 1-5 stars
- FR-REV-02: Submit written review
- FR-REV-05: Review eligibility (enrolled with ≥20% progress)
- FR-REV-06: One review per student per course; edit/delete allowed

**Target Roles:** Student (S)

**Proposed Layout:**

```
┌─────────────────────────────────────────────────────────┐
│ Leave a Review for [Course Title]                       │
├─────────────────────────────────────────────────────────┤
│                                                         │
│ Your Rating *                                           │
│ ☆ ☆ ☆ ☆ ☆ (clickable stars, hover effect)             │
│                                                         │
│ Your Review *                                           │
│ ┌─────────────────────────────────────────────────────┐ │
│ │ Share your experience with this course...           │ │
│ │                                                     │ │
│ │ (textarea, 500 character limit)                     │ │
│ │                                                     │ │
│ └─────────────────────────────────────────────────────┘ │
│ 0 / 500 characters                                      │
│                                                         │
│ [Cancel] [Submit Review]                                │
│                                                         │
│ Note: You can edit or delete your review later.        │
└─────────────────────────────────────────────────────────┘
```

**Validation:**
- Rating required (1-5 stars)
- Review text required, 10-500 characters
- Check eligibility: enrolled + ≥20% progress (server-side)
- Prevent duplicate reviews (one per student per course)

**States:**
- Empty (form ready)
- Filling (character count updates)
- Submitting (button loading)
- Success (confirmation message, redirect to course detail)
- Error (validation messages, eligibility error)
- Edit mode (pre-filled with existing review)

**Reusable Components:**
- Modal Dialog (`.modal`)
- Star Rating Input (interactive `_StarRatingInput.cshtml`)
- Textarea (`.form-control`)
- Primary Button (`btn-primary`)
- Character Counter
- Toast Notification (success/error)

**Viewports Required:** Desktop, Tablet, Mobile (modal responsive)

**Trigger Points:**
- Course detail page: "Write a Review" button (if eligible)
- Course player: "Rate this course" prompt after completion
- Student dashboard: Prompt for completed courses without reviews

---

### SW-NEW-03: Purchase History

**Status:** Missing  
**Priority:** P1 — High  
**Related Requirements:**
- FR-PAY-06: Students shall view purchase history
- FR-PAY-07: Students shall obtain receipt for each purchase

**Target Roles:** Student (S)

**Proposed Layout:**

```
┌─────────────────────────────────────────────────────────┐
│ Sidebar │ Purchase History                              │
│         ├───────────────────────────────────────────────┤
│         │ Filter: [All] [This Month] [This Year]        │
│         │ Total Spent: $324.97                          │
│         ├───────────────────────────────────────────────┤
│         │ Purchase #12345 · Nov 15, 2026                │
│         │ ┌───────────────────────────────────────────┐ │
│         │ │ Introduction to Web Development           │ │
│         │ │ $49.99                                    │ │
│         │ │ [Download Receipt] [Go to Course]         │ │
│         │ └───────────────────────────────────────────┘ │
│         │                                               │
│         │ Purchase #12344 · Nov 10, 2026                │
│         │ ┌───────────────────────────────────────────┐ │
│         │ │ Advanced JavaScript (3 courses)           │ │
│         │ │ Course 1: $49.99                          │ │
│         │ │ Course 2: $39.99                          │ │
│         │ │ Course 3: $29.99                          │ │
│         │ │ Discount: -$24.00 (20% off)               │ │
│         │ │ Total: $95.97                             │ │
│         │ │ [Download Receipt] [View Courses]         │ │
│         │ └───────────────────────────────────────────┘ │
│         │                                               │
│         │ [Pagination: 1 2 3 ... 10]                    │
└─────────────────────────────────────────────────────────┘
```

**Data Display:**
- Purchase date and ID
- Course titles (with links)
- Individual prices
- Discounts/coupons applied
- Total amount paid
- Payment method (last 4 digits)
- Receipt download (PDF)

**Empty State:**
- "No purchases yet. Browse courses to get started."
- [Browse Courses] button

**Reusable Components:**
- Workspace Sidebar
- Page Heading
- Card (`.card`) for each purchase
- Badge for payment status
- Primary Button
- Pagination

**Viewports Required:** Desktop, Tablet, Mobile

---

### SW-NEW-04: Notes and Bookmarks (Player Feature)

**Status:** Partially missing  
**Priority:** P1 — High  
**Related Requirements:**
- FR-LRN-04: Students shall take notes while watching videos
- FR-LRN-05: Students shall bookmark lessons for later review

**Target Roles:** Student (S)

**Proposed Layout (Notes Panel in Course Player):**

```
┌─────────────────────────────────────────────┐
│ [Video Player Area]                         │
├─────────────────────────────────────────────┤
│ Tabs: [Overview] [Notes] [Bookmarks] [Q&A]  │
├─────────────────────────────────────────────┤
│ Notes Tab:                                  │
│ ┌─────────────────────────────────────────┐ │
│ │ [Add Note at 05:32] button              │ │
│ ├─────────────────────────────────────────┤ │
│ │ Note · Section 1, Lesson 2 · 05:32      │ │
│ │ "This is an important concept..."       │ │
│ │ [Edit] [Delete] [Jump to Timestamp]     │ │
│ ├─────────────────────────────────────────┤ │
│ │ Note · Section 1, Lesson 1 · 12:15      │ │
│ │ "Remember to practice this daily"       │ │
│ │ [Edit] [Delete] [Jump to Timestamp]     │ │
│ └─────────────────────────────────────────┘ │
│                                             │
│ Bookmarks Tab:                              │
│ ┌─────────────────────────────────────────┐ │
│ │ [Bookmark This Lesson] (if not bookmarked)│
│ ├─────────────────────────────────────────┤ │
│ │ 🔖 Section 2, Lesson 5: Advanced Topics │ │
│ │ [Go to Lesson] [Remove Bookmark]        │ │
│ ├─────────────────────────────────────────┤ │
│ │ 🔖 Section 1, Lesson 3: Getting Started │ │
│ │ [Go to Lesson] [Remove Bookmark]        │ │
│ └─────────────────────────────────────────┘ │
└─────────────────────────────────────────────┘
```

**Features:**
- Notes auto-capture current timestamp
- Notes searchable and filterable by lesson/section
- Bookmarks show lesson title and section
- Jump to bookmarked lesson from list
- Export notes (optional)

**Reusable Components:**
- Tab Navigation
- Text Input / Textarea (`.form-control`)
- Primary / Secondary Buttons
- Badge (for timestamps)
- Icon buttons (edit, delete)

**Viewports Required:** Desktop, Tablet, Mobile (tabs may become dropdown on mobile)

---

### SW-NEW-05: Quiz Taking Interface

**Status:** Missing  
**Priority:** P0 — Critical  
**Related Requirements:**
- FR-QUIZ-02: Multiple-choice questions
- FR-QUIZ-03: True/false questions
- FR-QUIZ-04: Fill-in-the-blank questions
- FR-QUIZ-05: Results display instantly with explanations
- FR-QUIZ-06: Minimum passing score
- FR-QUIZ-07: Record every attempt

**Target Roles:** Student (S)

**Proposed Layout:**

```
┌─────────────────────────────────────────────────────────┐
│ Sidebar │ Quiz: Section 1 Final Assessment              │
│         ├───────────────────────────────────────────────┤
│         │ Question 1 of 10 · Passing Score: 70%         │
│         │ [Progress: ████████░░ 10%]                    │
│         ├───────────────────────────────────────────────┤
│         │ What is the correct syntax for a function?    │
│         │                                               │
│         │ ○ function myFunc() {}                        │
│         │ ○ func myFunc() {}                            │
│         │ ○ def myFunc() {}                             │
│         │ ○ fn myFunc() {}                              │
│         │                                               │
│         │ [Previous] [Next]                             │
│         │                                               │
│         │ Question Navigator (Sidebar):                 │
│         │ [1✓] [2✓] [3✓] [4○] [5○] [6○] [7○] [8○] [9○] [10○]│
│         │ ✓ Answered · ○ Not answered                   │
│         │                                               │
│         │ [Submit Quiz]                                 │
└─────────────────────────────────────────────────────────┘
```

**Question Types:**

**Multiple Choice:**
```
┌───────────────────────────────────────────┐
│ Question text here                        │
│ ○ Option A                                │
│ ○ Option B (selected)                     │
│ ○ Option C                                │
│ ○ Option D                                │
└───────────────────────────────────────────┘
```

**True/False:**
```
┌───────────────────────────────────────────┐
│ Statement to evaluate                     │
│ ○ True                                    │
│ ○ False (selected)                        │
└───────────────────────────────────────────┘
```

**Fill-in-the-Blank:**
```
┌───────────────────────────────────────────┐
│ The capital of France is _______          │
│ [Paris____________]                       │
│ (text input)                              │
└───────────────────────────────────────────┘
```

**Results Screen:**

```
┌─────────────────────────────────────────────────────────┐
│ Quiz Results: Section 1 Final Assessment                │
├─────────────────────────────────────────────────────────┤
│ ┌─────────────────────────────────────────────────────┐ │
│ │ 🎉 Congratulations! You Passed!                     │ │
│ │                                                     │ │
│ │ Your Score: 8 / 10 (80%)                            │ │
│ │ Passing Score: 7 / 10 (70%)                         │ │
│ │                                                     │ │
│ │ Time Taken: 12 minutes                              │ │
│ │ Date: Nov 27, 2026                                  │ │
│ └─────────────────────────────────────────────────────┘ │
├─────────────────────────────────────────────────────────┤
│ Question 1: ✅ Correct                                  │
│ What is the correct syntax for a function?             │
│ Your answer: function myFunc() {}                      │
│ ✓ Correct! Functions are declared with...             │
├─────────────────────────────────────────────────────────┤
│ Question 2: ✅ Correct                                  │
│ ...                                                    │
├─────────────────────────────────────────────────────────┤
│ Question 4: ❌ Incorrect                                │
│ What is a closure?                                     │
│ Your answer: A function inside another function        │
│ Correct answer: A function with access to outer scope  │
│ 💡 Explanation: A closure gives you access to...       │
├─────────────────────────────────────────────────────────┤
│ [Retake Quiz] [Continue to Next Lesson]                 │
└─────────────────────────────────────────────────────────┘
```

**Features:**
- Question navigation (jump to any question)
- Save progress (auto-save answers)
- Warning on submit if questions unanswered
- Instant feedback after submission
- Detailed explanation for each question
- Pass/fail indicator with passing score threshold
- Retry allowed (per FR-QUIZ-08, unlimited proposed)

**Reusable Components:**
- Workspace Sidebar (quiz navigation)
- Page Heading
- Radio Button Group (`.form-check`)
- Text Input (`.form-control`)
- Progress Bar
- Primary Button (`btn-primary`)
- Badge (pass/fail status)
- Alert (`.alert-success`, `.alert-danger`)

**Viewports Required:** Desktop, Tablet, Mobile

---

### SW-NEW-06-10: Responsive Variants (Tablet/Mobile)

**Status:** Desktop only  
**Priority:** P2 — Medium  

**Missing Responsive Screens:**
- SW-NEW-06: Grades and Submissions (Tablet/Mobile for 1:1752)
- SW-NEW-07: Certificates Archive (Tablet/Mobile for 1:4150)
- SW-NEW-08: Course Detail (Tablet/Mobile for 1:2191)
- SW-NEW-09: Discussion/Q&A (Tablet/Mobile for 1:3226, 1:3035)
- SW-NEW-10: Course Completion (Tablet/Mobile for 1:4619)

**General Responsive Strategy:**
- Sidebar collapses to hamburger menu
- Tables become card lists on mobile
- Multi-column layouts stack vertically
- Touch-friendly button sizes (minimum 44×44px)
- Sticky headers on scroll

**Reusable Components:**
- Mobile Navigation Drawer
- Responsive Tables (card view on mobile)
- Collapsible sections
- Bottom sheet dialogs (mobile alternative to modals)

**Viewports Required:** Tablet (768-834px), Mobile (390px) for each screen

---

## 4. Instructor Workspace Screens (Critical Gap)

### IW-NEW-01: Instructor Dashboard

**Status:** Missing  
**Priority:** P0 — Critical  
**Related Requirements:**
- FR-COURSE-10: Comprehensive instructor dashboard
- FR-COURSE-06: View enrollment statistics and revenue
- FR-ANL-01, FR-ANL-02, FR-ANL-03, FR-ANL-04: Analytics charts

**Target Roles:** Instructor (I)

**Proposed Layout:**

```
┌─────────────────────────────────────────────────────────┐
│ Sidebar │ Instructor Dashboard                          │
│ ┌─────┐ ├───────────────────────────────────────────────┤
│ │Dash │ │ Welcome back, [Instructor Name]!              │
│ │Crse │ ├───────────────────────────────────────────────┤
│ │Stdnt│ │ Quick Stats                                   │
│ │Anlyt│ │ ┌───────────┬───────────┬───────────┬────────┐│
│ │Earn │ │ │ 5 Courses │ 1,234     │ $12,450   │ 4.7 ⭐ ││
│ └─────┘ │ │ Published │ Students  │ Earnings  │ Rating ││
│         │ └───────────┴───────────┴───────────┴────────┘│
│         ├───────────────────────────────────────────────┤
│         │ My Courses                      [+ New Course] │
│         │ ┌─────────────────────────────────────────────┐│
│         │ │ [Thumbnail] Introduction to Web Dev         ││
│         │ │ Status: Published · 450 students            ││
│         │ │ ⭐ 4.8 (120 reviews) · $1,250 this month    ││
│         │ │ [View] [Edit] [Analytics]                   ││
│         │ ├─────────────────────────────────────────────┤│
│         │ │ [Thumbnail] Advanced JavaScript             ││
│         │ │ Status: Draft · 0 students                  ││
│         │ │ [Continue Editing] [Preview] [Submit]       ││
│         │ ├─────────────────────────────────────────────┤│
│         │ │ [Thumbnail] React Masterclass               ││
│         │ │ Status: Pending Approval · Submitted 2 days ││
│         │ │ [View Submission] [Edit]                    ││
│         │ └─────────────────────────────────────────────┘│
│         ├───────────────────────────────────────────────┤
│         │ Recent Activity                                │
│         │ • New enrollment in "Intro to Web Dev"         │
│         │ • New question in "Advanced JavaScript"        │
│         │ • Course "React Masterclass" approved by admin │
│         │ [View All Activity →]                          │
│         ├───────────────────────────────────────────────┤
│         │ Pending Actions                                │
│         │ • 3 unanswered student questions               │
│         │ • 1 course awaiting final approval step        │
│         │ [Go to Q&A] [Review Course]                    │
└─────────────────────────────────────────────────────────┘
```

**Dashboard Widgets:**
- Total courses (published/draft/pending)
- Total students enrolled
- Total earnings (this month/all time)
- Average instructor rating
- Pending actions (questions, approvals)
- Recent activity feed

**Reusable Components:**
- Workspace Sidebar (instructor variant)
- Page Heading
- Dashboard Widget Cards
- Course Card (instructor variant with status)
- Badge (status: Draft, Published, Pending, Rejected)
- Primary Button
- Activity Feed List

**Viewports Required:** Desktop, Tablet, Mobile

---

### IW-NEW-02: Course Builder (Create/Edit Course)

**Status:** Missing  
**Priority:** P0 — Critical  
**Related Requirements:**
- FR-COURSE-01: Create courses with description and thumbnail
- FR-COURSE-02: Title, description, price, level, thumbnail, status
- FR-COURSE-03: Set price, discounts, level
- FR-COURSE-04: Edit courses and content
- FR-COURSE-08: Organize into sections and lessons
- FR-BLD-01: Drag-and-drop ordering
- FR-BLD-02: Preview course
- FR-BLD-03: Save as draft
- FR-BLD-04: Publish/submit for approval
- FR-BLD-08: Interactive course builder

**Target Roles:** Instructor (I)

**Proposed Layout (Multi-Step):**

**Step 1: Course Basics**

```
┌─────────────────────────────────────────────────────────┐
│ Sidebar │ Create New Course                             │
│         ├───────────────────────────────────────────────┤
│         │ Step 1 of 4: Basic Information                │
│         │ ●━━━○━━━○━━━○                                 │
│         ├───────────────────────────────────────────────┤
│         │ Course Title *                                │
│         │ [_____________________________________]        │
│         │                                               │
│         │ Course Description *                          │
│         │ ┌───────────────────────────────────────────┐ │
│         │ │ Rich text editor with formatting          │ │
│         │ │ (bold, italic, lists, links)              │ │
│         │ └───────────────────────────────────────────┘ │
│         │                                               │
│         │ Category * [Web Development ▾]                │
│         │ Subcategory * [JavaScript ▾]                  │
│         │                                               │
│         │ Level * [○ Beginner ○ Intermediate ○ Advanced]│
│         │                                               │
│         │ Course Thumbnail *                            │
│         │ ┌─────────────┐                              │
│         │ │ [Upload     │ Recommended: 1280×720px       │
│         │ │  Image]     │ Max size: 2MB                 │
│         │ └─────────────┘                              │
│         │                                               │
│         │ [Save Draft] [Cancel] [Next: Pricing →]       │
└─────────────────────────────────────────────────────────┘
```

**Step 2: Pricing**

```
┌─────────────────────────────────────────────────────────┐
│ Step 2 of 4: Pricing                                    │
│ ●━━━●━━━○━━━○                                           │
├─────────────────────────────────────────────────────────┤
│ Course Price *                                          │
│ ○ Free                                                  │
│ ● Paid: $ [49.99____]                                   │
│                                                         │
│ Discount (Optional)                                     │
│ Promotional Discount: [0_______] %                      │
│ Valid until: [MM/DD/YYYY____]                           │
│                                                         │
│ Preview:                                                │
│ ┌───────────────────────────────────────────────────┐  │
│ │ Original Price: $49.99                            │  │
│ │ Discount (20%): -$10.00                           │  │
│ │ Final Price: $39.99                               │  │
│ └───────────────────────────────────────────────────┘  │
│                                                         │
│ [← Back] [Save Draft] [Next: Curriculum →]              │
└─────────────────────────────────────────────────────────┘
```

**Step 3: Curriculum Builder**

```
┌─────────────────────────────────────────────────────────┐
│ Step 3 of 4: Curriculum                                 │
│ ●━━━●━━━●━━━○                                           │
├─────────────────────────────────────────────────────────┤
│ [+ Add Section]                                         │
│                                                         │
│ ☰ Section 1: Introduction ▼                [Edit] [Del]│
│ ├─ ☰ Lesson 1: Welcome Video (5:30)        [Edit] [Del]│
│ │  📹 welcome.mp4 · Status: Uploaded                   │
│ ├─ ☰ Lesson 2: Course Overview (12:15)     [Edit] [Del]│
│ │  📹 overview.mp4 · Status: Processing...             │
│ ├─ [+ Add Lesson]                                       │
│ │                                                       │
│ ☰ Section 2: Advanced Topics ▼             [Edit] [Del]│
│ ├─ ☰ Lesson 1: Advanced Concepts (25:00)   [Edit] [Del]│
│ │  📹 advanced.mp4 · Status: Ready                     │
│ ├─ [+ Add Lesson] [+ Add Quiz]                         │
│ │                                                       │
│ [+ Add Section]                                         │
│                                                         │
│ Total: 2 sections, 3 lessons, 42:45 duration           │
│                                                         │
│ [← Back] [Save Draft] [Next: Review →]                  │
└─────────────────────────────────────────────────────────┘
```

**Drag-and-Drop Features:**
- Drag handle (☰) on sections and lessons
- Visual feedback on hover (highlight drop zone)
- Reorder sections
- Reorder lessons within/across sections
- Smooth animation on drop

**Add Lesson Dialog:**

```
┌─────────────────────────────────────────────┐
│ Add Lesson                             [×]  │
├─────────────────────────────────────────────┤
│ Lesson Title *                              │
│ [_________________________________]          │
│                                             │
│ Upload Video *                              │
│ ┌───────────────────────────────────────┐  │
│ │ [Choose File] or drag & drop here    │  │
│ │ Supported: MP4, MOV, AVI              │  │
│ │ Max size: 2GB                         │  │
│ └───────────────────────────────────────┘  │
│                                             │
│ Or Video URL (YouTube, Vimeo):              │
│ [_________________________________]          │
│                                             │
│ Lesson Description (Optional)               │
│ ┌───────────────────────────────────────┐  │
│ │                                       │  │
│ └───────────────────────────────────────┘  │
│                                             │
│ [Cancel] [Add Lesson]                       │
└─────────────────────────────────────────────┘
```

**Step 4: Review & Publish**

```
┌─────────────────────────────────────────────────────────┐
│ Step 4 of 4: Review & Publish                           │
│ ●━━━●━━━●━━━●                                           │
├─────────────────────────────────────────────────────────┤
│ Course Summary                                          │
│ ┌─────────────────────────────────────────────────────┐ │
│ │ [Thumbnail]  Introduction to Web Development        │ │
│ │              Web Development > JavaScript           │ │
│ │              Level: Beginner · Price: $49.99        │ │
│ │                                                     │ │
│ │ 2 sections · 3 lessons · 42:45 total duration       │ │
│ │ Description: Lorem ipsum dolor sit amet...          │ │
│ └─────────────────────────────────────────────────────┘ │
│                                                         │
│ Readiness Check                                         │
│ ✅ Course title and description complete                │
│ ✅ Thumbnail uploaded                                   │
│ ✅ At least 1 section with 1 lesson                     │
│ ✅ All videos processed successfully                    │
│ ✅ Minimum course duration: 30 minutes (42:45)          │
│                                                         │
│ [← Back] [Save as Draft] [Preview] [Submit for Approval]│
│                                                         │
│ Note: Once submitted, your course will be reviewed by   │
│ our team. You'll be notified of approval within 2-3 days.│
└─────────────────────────────────────────────────────────┘
```

**Course States & Actions:**
- **Draft:** [Save Draft], [Continue Editing], [Preview], [Submit for Approval]
- **Pending Approval:** [View Submission], [Edit] (creates new version)
- **Published:** [Edit], [Unpublish], [View Analytics]
- **Rejected:** [View Feedback], [Edit & Resubmit]

**Reusable Components:**
- Workspace Sidebar
- Multi-Step Progress Indicator
- Form Inputs (`.form-control`)
- File Upload (drag-and-drop zone)
- Rich Text Editor (CKEditor/TinyMCE/Quill)
- Drag Handle (☰ icon)
- Badge (video processing status)
- Modal Dialog (Add Lesson, Add Quiz)
- Primary / Secondary Buttons
- Alert (validation errors, submission confirmation)

**Viewports Required:** Desktop (primary), Tablet (limited), Mobile (not recommended for complex builder)

---

### IW-NEW-03: Video Upload Interface

**Status:** Missing  
**Priority:** P0 — Critical  
**Related Requirements:**
- FR-VID-01: Upload videos to Azure Blob Storage
- FR-VID-05: Show upload progress and processing status, report failures with retry
- FR-VID-06: Validate type and size
- FR-BLD-05: Bulk upload

**Target Roles:** Instructor (I)

**Proposed Layout (Integrated in Curriculum Builder):**

**Single Upload:**

```
┌─────────────────────────────────────────────┐
│ Upload Lesson Video                         │
├─────────────────────────────────────────────┤
│ ┌─────────────────────────────────────────┐ │
│ │ 📁 Drag & drop video here               │ │
│ │                                         │ │
│ │       or [Choose File]                  │ │
│ │                                         │ │
│ │ Supported: MP4, MOV, AVI, MKV           │ │
│ │ Max size: 2GB                           │ │
│ └─────────────────────────────────────────┘ │
└─────────────────────────────────────────────┘
```

**Upload Progress:**

```
┌─────────────────────────────────────────────┐
│ Uploading: welcome.mp4                      │
│ ████████████████░░░░ 75%                    │
│ 1.5 GB / 2.0 GB · 30 seconds remaining      │
│ [Cancel Upload]                             │
└─────────────────────────────────────────────┘
```

**Processing Status:**

```
┌─────────────────────────────────────────────┐
│ ✅ welcome.mp4 uploaded successfully        │
│ ⏳ Processing video...                      │
│ This may take a few minutes. You can leave │
│ this page — we'll notify you when done.    │
└─────────────────────────────────────────────┘
```

**Processing Complete:**

```
┌─────────────────────────────────────────────┐
│ ✅ welcome.mp4 ready                        │
│ Duration: 5:30 · Resolution: 1920×1080     │
│ Thumbnail auto-generated                    │
│ [Preview] [Replace] [Delete]                │
└─────────────────────────────────────────────┘
```

**Upload Error:**

```
┌─────────────────────────────────────────────┐
│ ❌ Upload failed: welcome.mp4               │
│ Error: File size exceeds 2GB limit          │
│ [Try Again] [Choose Different File]         │
└─────────────────────────────────────────────┘
```

**Bulk Upload:**

```
┌─────────────────────────────────────────────────────────┐
│ Bulk Upload Videos                                      │
├─────────────────────────────────────────────────────────┤
│ [Choose Files] or drag multiple files here              │
│                                                         │
│ Upload Queue (3 files):                                 │
│ ┌─────────────────────────────────────────────────────┐ │
│ │ 1. welcome.mp4 (500 MB) ████████████████ 100% ✅     │ │
│ │ 2. overview.mp4 (1.2 GB) ████████░░░░░░░ 50% ⏳      │ │
│ │ 3. advanced.mp4 (800 MB) ░░░░░░░░░░░░░░░ 0% ⏸       │ │
│ └─────────────────────────────────────────────────────┘ │
│                                                         │
│ [Pause All] [Cancel All]                                │
│                                                         │
│ Note: Videos will be processed in the background.       │
│ You can continue editing while uploads complete.        │
└─────────────────────────────────────────────────────────┘
```

**Validation:**
- File type: MP4, MOV, AVI, MKV only
- Max size: 2GB per file (configurable)
- Min duration: 30 seconds (proposed)
- Max duration: 4 hours (proposed)

**Reusable Components:**
- File Upload Zone (drag-and-drop)
- Progress Bar (`.progress`)
- Badge (status: Uploading, Processing, Ready, Failed)
- Primary / Secondary Buttons
- Toast Notification (success/error)
- Loading Spinner

**Viewports Required:** Desktop (primary), Tablet

---

### IW-NEW-04: Quiz Authoring Interface

**Status:** Missing  
**Priority:** P0 — Critical  
**Related Requirements:**
- FR-QUIZ-01: Create quizzes at end of sections or courses
- FR-QUIZ-02: Multiple-choice questions
- FR-QUIZ-03: True/false questions
- FR-QUIZ-04: Fill-in-the-blank questions
- FR-QUIZ-06: Minimum passing score

**Target Roles:** Instructor (I)

**Proposed Layout:**

```
┌─────────────────────────────────────────────────────────┐
│ Sidebar │ Create Quiz: Section 1 Final Assessment       │
│         ├───────────────────────────────────────────────┤
│         │ Quiz Title *                                  │
│         │ [Section 1 Final Assessment____________]      │
│         │                                               │
│         │ Passing Score (%) *                           │
│         │ [70___] % (minimum to pass)                   │
│         │                                               │
│         │ Quiz Description (Optional)                   │
│         │ ┌───────────────────────────────────────────┐ │
│         │ │ Test your knowledge of section 1...       │ │
│         │ └───────────────────────────────────────────┘ │
│         ├───────────────────────────────────────────────┤
│         │ Questions                      [+ Add Question]│
│         │                                               │
│         │ ☰ Question 1 (Multiple Choice) ▼  [Edit] [Del]│
│         │   What is the correct syntax for a function?  │
│         │   A. function myFunc() {}                     │
│         │   B. func myFunc() {}                         │
│         │   C. def myFunc() {}                          │
│         │   D. fn myFunc() {}                           │
│         │   Correct: A                                  │
│         │                                               │
│         │ ☰ Question 2 (True/False) ▼       [Edit] [Del]│
│         │   JavaScript is a compiled language.          │
│         │   Correct: False                              │
│         │                                               │
│         │ ☰ Question 3 (Fill-in-Blank) ▼    [Edit] [Del]│
│         │   The capital of France is _______            │
│         │   Correct: Paris                              │
│         │                                               │
│         │ [+ Add Question]                              │
│         │                                               │
│         │ Total: 3 questions · Estimated time: 10 min   │
│         │                                               │
│         │ [Save Draft] [Preview Quiz] [Publish Quiz]    │
└─────────────────────────────────────────────────────────┘
```

**Add/Edit Question Dialog:**

**Multiple Choice:**

```
┌─────────────────────────────────────────────────────────┐
│ Add Question: Multiple Choice                      [×]  │
├─────────────────────────────────────────────────────────┤
│ Question Text *                                         │
│ ┌─────────────────────────────────────────────────────┐ │
│ │ What is the correct syntax for a function?          │ │
│ └─────────────────────────────────────────────────────┘ │
│                                                         │
│ Options (2-6 options) *                                 │
│ ○ A: [function myFunc() {}_________________] [× Remove] │
│ ○ B: [func myFunc() {}____________________] [× Remove] │
│ ○ C: [def myFunc() {}______________________] [× Remove] │
│ ○ D: [fn myFunc() {}______________________] [× Remove] │
│ [+ Add Option]                                          │
│                                                         │
│ Correct Answer *                                        │
│ Select: [A ▾]                                           │
│                                                         │
│ Explanation (Optional)                                  │
│ ┌─────────────────────────────────────────────────────┐ │
│ │ Functions in JavaScript are declared with the       │ │
│ │ 'function' keyword...                               │ │
│ └─────────────────────────────────────────────────────┘ │
│                                                         │
│ [Cancel] [Save Question]                                │
└─────────────────────────────────────────────────────────┘
```

**True/False:**

```
┌─────────────────────────────────────────────┐
│ Add Question: True/False               [×]  │
├─────────────────────────────────────────────┤
│ Statement *                                 │
│ ┌─────────────────────────────────────────┐ │
│ │ JavaScript is a compiled language.      │ │
│ └─────────────────────────────────────────┘ │
│                                             │
│ Correct Answer *                            │
│ ○ True  ● False                             │
│                                             │
│ Explanation (Optional)                      │
│ ┌─────────────────────────────────────────┐ │
│ │ JavaScript is interpreted, not compiled.│ │
│ └─────────────────────────────────────────┘ │
│                                             │
│ [Cancel] [Save Question]                    │
└─────────────────────────────────────────────┘
```

**Fill-in-the-Blank:**

```
┌─────────────────────────────────────────────┐
│ Add Question: Fill in the Blank        [×]  │
├─────────────────────────────────────────────┤
│ Question Text *                             │
│ ┌─────────────────────────────────────────┐ │
│ │ The capital of France is _______        │ │
│ └─────────────────────────────────────────┘ │
│                                             │
│ Use _______ for blank(s)                    │
│                                             │
│ Accepted Answers * (case-insensitive)       │
│ [Paris_______________________] [× Remove]   │
│ [+ Add Alternate Answer]                    │
│                                             │
│ Explanation (Optional)                      │
│ ┌─────────────────────────────────────────┐ │
│ │ Paris is the capital and largest city   │ │
│ │ of France.                              │ │
│ └─────────────────────────────────────────┘ │
│                                             │
│ [Cancel] [Save Question]                    │
└─────────────────────────────────────────────┘
```

**Reusable Components:**
- Workspace Sidebar
- Form Inputs (`.form-control`)
- Radio Button Group (`.form-check`)
- Textarea
- Drag Handle (☰) for question reordering
- Modal Dialog (Add/Edit Question)
- Primary / Secondary Buttons
- Badge (question type)

**Viewports Required:** Desktop (primary), Tablet

---

### IW-NEW-05: Course Analytics Dashboard

**Status:** Missing  
**Priority:** P0 — Critical  
**Related Requirements:**
- FR-COURSE-06: View enrollment statistics and revenue
- FR-COURSE-07: Detailed enrollment statistics per course
- FR-ANL-01: Best-selling courses chart
- FR-ANL-02: Course completion rates chart
- FR-ANL-03: Instructor earnings chart
- FR-ANL-04: Student engagement metrics chart
- FR-ANL-06: Chart.js rendering

**Target Roles:** Instructor (I)

**Proposed Layout:**

```
┌─────────────────────────────────────────────────────────┐
│ Sidebar │ Analytics: Introduction to Web Development    │
│         ├───────────────────────────────────────────────┤
│         │ [All Courses ▾] [Last 30 Days ▾]              │
│         ├───────────────────────────────────────────────┤
│         │ Key Metrics                                   │
│         │ ┌─────────┬─────────┬─────────┬──────────────┐│
│         │ │ 450     │ $1,250  │ 4.8 ⭐  │ 65%          ││
│         │ │Students │ Earnings│ Rating  │ Completion   ││
│         │ └─────────┴─────────┴─────────┴──────────────┘│
│         ├───────────────────────────────────────────────┤
│         │ Enrollment Trend (Chart.js Line Chart)        │
│         │ ┌─────────────────────────────────────────────┐│
│         │ │       •                                     ││
│         │ │      ╱ ╲      •                             ││
│         │ │     •   ╲    ╱ ╲                            ││
│         │ │    ╱     ╲  •   ╲   •                       ││
│         │ │   •       ╲╱     ╲ ╱                        ││
│         │ │                   •                         ││
│         │ │ Jan  Feb  Mar  Apr  May  Jun                ││
│         │ └─────────────────────────────────────────────┘│
│         ├───────────────────────────────────────────────┤
│         │ Revenue Breakdown (Chart.js Bar Chart)        │
│         │ ┌─────────────────────────────────────────────┐│
│         │ │ ███                                         ││
│         │ │ ███     ███████                             ││
│         │ │ ███     ███████           ███████           ││
│         │ │ ███     ███████   ███     ███████   ███     ││
│         │ │ Jan     Feb       Mar     Apr       May     ││
│         │ └─────────────────────────────────────────────┘│
│         ├───────────────────────────────────────────────┤
│         │ Course Completion Rate (Chart.js Doughnut)    │
│         │ ┌─────────────────────────────────────────────┐│
│         │ │        ╱╲                                   ││
│         │ │       │65%│    65% Completed                ││
│         │ │        ╲╱     25% In Progress               ││
│         │ │               10% Dropped                   ││
│         │ └─────────────────────────────────────────────┘│
│         ├───────────────────────────────────────────────┤
│         │ Student Engagement                            │
│         │ ┌─────────────────────────────────────────────┐│
│         │ │ Avg. Watch Time: 3.5 hours / week          ││
│         │ │ Avg. Lessons Completed: 5 / week            ││
│         │ │ Most Active Day: Tuesday                    ││
│         │ │ Peak Hours: 6-9 PM                          ││
│         │ └─────────────────────────────────────────────┘│
│         ├───────────────────────────────────────────────┤
│         │ Student List (Top Performers)                 │
│         │ ┌─────────────────────────────────────────────┐│
│         │ │ Name        Progress  Last Active  Enrolled ││
│         │ │ John Doe    100%      2 hours ago  Jan 15  ││
│         │ │ Jane Smith  85%       1 day ago    Feb 3   ││
│         │ │ ...                                         ││
│         │ │ [View All Students →]                       ││
│         │ └─────────────────────────────────────────────┘│
│         │                                               │
│         │ [Export Report (PDF)] [Export Data (CSV)]     │
└─────────────────────────────────────────────────────────┘
```

**Charts (Chart.js):**
1. **Line Chart:** Enrollment trend over time
2. **Bar Chart:** Revenue by month
3. **Doughnut/Pie Chart:** Completion rate breakdown
4. **Bar Chart:** Engagement metrics (watch time, lessons completed)

**Filters:**
- Date range: Last 7 days, Last 30 days, Last 90 days, All time, Custom range
- Course selector: All courses or specific course

**Reusable Components:**
- Workspace Sidebar
- Dashboard Widget Cards
- Chart.js charts (`.chart-container`)
- Data Table
- Filter Dropdowns
- Primary Button (export actions)

**Viewports Required:** Desktop (primary), Tablet

---

### IW-NEW-06: Q&A Management Panel

**Status:** Missing  
**Priority:** P1 — High  
**Related Requirements:**
- FR-QA-01: Instructors respond to student questions

**Target Roles:** Instructor (I)

**Proposed Layout:**

```
┌─────────────────────────────────────────────────────────┐
│ Sidebar │ Q&A Management                                │
│         ├───────────────────────────────────────────────┤
│         │ Filter: [All Questions ▾] [All Courses ▾]     │
│         │ [🔴 Unanswered] [💬 Answered] [All]           │
│         ├───────────────────────────────────────────────┤
│         │ 🔴 Unanswered (3)                             │
│         │ ┌─────────────────────────────────────────────┐│
│         │ │ Course: Intro to Web Dev · Section 2, L3   ││
│         │ │ Student: John Doe · 2 hours ago            ││
│         │ │ "How do I implement closures in JS?"        ││
│         │ │ [View & Answer]                             ││
│         │ ├─────────────────────────────────────────────┤│
│         │ │ Course: Advanced JS · Section 1, L5        ││
│         │ │ Student: Jane Smith · 5 hours ago          ││
│         │ │ "Can you explain the prototype chain?"      ││
│         │ │ [View & Answer]                             ││
│         │ └─────────────────────────────────────────────┘│
│         ├───────────────────────────────────────────────┤
│         │ 💬 Recently Answered                          │
│         │ ┌─────────────────────────────────────────────┐│
│         │ │ Course: React Masterclass · Section 3, L2  ││
│         │ │ Student: Bob Johnson · You answered 1 day  ││
│         │ │ "What's the difference between state/props?"││
│         │ │ [View Thread]                               ││
│         │ └─────────────────────────────────────────────┘│
│         │ [Pagination: 1 2 3 ... 10]                    │
└─────────────────────────────────────────────────────────┘
```

**Question Detail & Answer:**

```
┌─────────────────────────────────────────────────────────┐
│ ← Back to Q&A                                           │
├─────────────────────────────────────────────────────────┤
│ Course: Introduction to Web Development                 │
│ Section 2, Lesson 3: Advanced Concepts                  │
├─────────────────────────────────────────────────────────┤
│ Question by John Doe · 2 hours ago                      │
│ ┌─────────────────────────────────────────────────────┐ │
│ │ How do I implement closures in JavaScript?          │ │
│ │                                                     │ │
│ │ I'm having trouble understanding how closures work. │ │
│ │ Can you provide a simple example?                   │ │
│ └─────────────────────────────────────────────────────┘ │
│                                                         │
│ Your Answer                                             │
│ ┌─────────────────────────────────────────────────────┐ │
│ │ Great question! A closure is...                     │ │
│ │                                                     │ │
│ │ (Rich text editor)                                  │ │
│ └─────────────────────────────────────────────────────┘ │
│                                                         │
│ [Cancel] [Post Answer]                                  │
└─────────────────────────────────────────────────────────┘
```

**Reusable Components:**
- Workspace Sidebar
- Filter Buttons (tabs)
- Badge (unanswered status)
- Card (`.card`) for each question
- Rich Text Editor (answer form)
- Primary Button

**Viewports Required:** Desktop, Tablet, Mobile

---

### IW-NEW-07: Announcement Management

**Status:** Missing  
**Priority:** P1 — High  
**Related Requirements:**
- FR-ANN-01: Instructors manage course announcements (create, edit, delete)

**Target Roles:** Instructor (I)

**Proposed Layout:**

```
┌─────────────────────────────────────────────────────────┐
│ Sidebar │ Announcements: Intro to Web Development       │
│         ├───────────────────────────────────────────────┤
│         │ [+ New Announcement]                          │
│         ├───────────────────────────────────────────────┤
│         │ Announcement · Nov 25, 2026                   │
│         │ ┌─────────────────────────────────────────────┐│
│         │ │ 📢 New Section Added: Advanced Topics       ││
│         │ │                                             ││
│         │ │ Hi everyone! I've just added a new section  ││
│         │ │ covering advanced JavaScript topics...      ││
│         │ │                                             ││
│         │ │ Sent to 450 students                        ││
│         │ │ [Edit] [Delete]                             ││
│         │ └─────────────────────────────────────────────┘│
│         │                                               │
│         │ Announcement · Nov 20, 2026                   │
│         │ ┌─────────────────────────────────────────────┐│
│         │ │ 🎉 Course Update: Quiz Added                ││
│         │ │                                             ││
│         │ │ A new quiz has been added to Section 1...   ││
│         │ │                                             ││
│         │ │ Sent to 450 students                        ││
│         │ │ [Edit] [Delete]                             ││
│         │ └─────────────────────────────────────────────┘│
└─────────────────────────────────────────────────────────┘
```

**Create/Edit Announcement Dialog:**

```
┌─────────────────────────────────────────────┐
│ New Announcement                       [×]  │
├─────────────────────────────────────────────┤
│ Title *                                     │
│ [New Section Added________________]         │
│                                             │
│ Message *                                   │
│ ┌─────────────────────────────────────────┐ │
│ │ Hi everyone! I've just added a new      │ │
│ │ section covering advanced topics...     │ │
│ │                                         │ │
│ │ (Rich text editor)                      │ │
│ └─────────────────────────────────────────┘ │
│                                             │
│ This announcement will be sent to all       │
│ enrolled students (450 students).           │
│                                             │
│ [Cancel] [Post Announcement]                │
└─────────────────────────────────────────────┘
```

**Reusable Components:**
- Workspace Sidebar
- Primary Button (New Announcement)
- Card (`.card`) for each announcement
- Modal Dialog (create/edit form)
- Rich Text Editor
- Confirmation Dialog (delete action)

**Viewports Required:** Desktop, Tablet, Mobile

---

## 5. Admin Workspace Screens

### AW-NEW-01: User Management

**Status:** Missing (dashboard overview exists: 1:1413)  
**Priority:** P1 — High  
**Related Requirements:**
- FR-ADM-01: Manage users (list, view, deactivate/reactivate)

**Target Roles:** Admin (A)

**Proposed Layout:**

```
┌─────────────────────────────────────────────────────────┐
│ Sidebar │ User Management                               │
│         ├───────────────────────────────────────────────┤
│         │ [Search users...] [Filters ▾]                 │
│         │ [All Users] [Students] [Instructors] [Admins] │
│         ├───────────────────────────────────────────────┤
│         │ Users Table                                   │
│         │ ┌─────────────────────────────────────────────┐│
│         │ │ Name        Role   Status  Joined  Actions ││
│         │ │ John Doe    Student Active Jan 15  [View]  ││
│         │ │ Jane Smith  Instruc Active Feb 3   [View]  ││
│         │ │ Bob Johnson Student Inactv Mar 10  [View]  ││
│         │ │ ...                                         ││
│         │ └─────────────────────────────────────────────┘│
│         │ [Pagination: 1 2 3 ... 50]                    │
└─────────────────────────────────────────────────────────┘
```

**User Detail View:**

```
┌─────────────────────────────────────────────────────────┐
│ ← Back to Users                                         │
├─────────────────────────────────────────────────────────┤
│ [Avatar] John Doe                   [Edit] [Deactivate] │
│ Student · john.doe@example.com · Joined: Jan 15, 2026   │
├─────────────────────────────────────────────────────────┤
│ Account Information                                     │
│ ┌─────────────────────────────────────────────────────┐ │
│ │ Email: john.doe@example.com                         │ │
│ │ Role: Student                                       │ │
│ │ Status: Active                                      │ │
│ │ Last Login: 2 hours ago                             │ │
│ │ Member Since: Jan 15, 2026                          │ │
│ └─────────────────────────────────────────────────────┘ │
│                                                         │
│ Enrolled Courses (5)                                    │
│ ┌─────────────────────────────────────────────────────┐ │
│ │ Introduction to Web Development · 45% complete      │ │
│ │ Advanced JavaScript · 80% complete                  │ │
│ │ ...                                                 │ │
│ └─────────────────────────────────────────────────────┘ │
│                                                         │
│ Purchase History ($324.97 total)                        │
│ ┌─────────────────────────────────────────────────────┐ │
│ │ Nov 15, 2026 · $49.99 · Introduction to Web Dev     │ │
│ │ Nov 10, 2026 · $95.97 · 3 courses (bundle)          │ │
│ │ ...                                                 │ │
│ └─────────────────────────────────────────────────────┘ │
│                                                         │
│ Activity Log                                            │
│ ┌─────────────────────────────────────────────────────┐ │
│ │ Nov 27, 2026 · Completed Lesson 5                   │ │
│ │ Nov 26, 2026 · Posted question in Q&A               │ │
│ │ Nov 25, 2026 · Enrolled in new course               │ │
│ │ ...                                                 │ │
│ └─────────────────────────────────────────────────────┘ │
└─────────────────────────────────────────────────────────┘
```

**Deactivate Confirmation:**

```
┌─────────────────────────────────────────────┐
│ Deactivate User                        [×]  │
├─────────────────────────────────────────────┤
│ Are you sure you want to deactivate this    │
│ user account?                               │
│                                             │
│ User: John Doe (john.doe@example.com)       │
│                                             │
│ This will:                                  │
│ • Revoke access to all courses              │
│ • Disable login                             │
│ • Preserve purchase history                 │
│                                             │
│ Reason (Optional):                          │
│ ┌─────────────────────────────────────────┐ │
│ │                                         │ │
│ └─────────────────────────────────────────┘ │
│                                             │
│ [Cancel] [Deactivate User]                  │
└─────────────────────────────────────────────┘
```

**Reusable Components:**
- Workspace Sidebar
- Data Table with sorting/filtering
- Badge (role, status)
- Primary / Secondary Buttons
- Modal Dialog (confirmation)
- Card (`.card`) for detail sections
- Pagination

**Viewports Required:** Desktop (primary), Tablet

---

### AW-NEW-02: Course Approval Workflow

**Status:** Missing (dashboard overview exists: 1:1413)  
**Priority:** P0 — Critical  
**Related Requirements:**
- FR-ADM-02: Course approval workflow (review, approve, reject)
- FR-ADM-08: Record approval decision with admin, time, reason
- FR-ADM-09: Notify instructor of decision
- FR-BLD-04: Course submission for approval

**Target Roles:** Admin (A)

**Proposed Layout:**

```
┌─────────────────────────────────────────────────────────┐
│ Sidebar │ Course Approval                               │
│         ├───────────────────────────────────────────────┤
│         │ [🕒 Pending] [✅ Approved] [❌ Rejected] [All] │
│         ├───────────────────────────────────────────────┤
│         │ Pending Approval (3)                          │
│         │ ┌─────────────────────────────────────────────┐│
│         │ │ [Thumbnail] Introduction to Python          ││
│         │ │ Instructor: Jane Smith                      ││
│         │ │ Submitted: 2 days ago · Category: Programming││
│         │ │ 3 sections · 15 lessons · 5 hours           ││
│         │ │ [Review Course]                             ││
│         │ ├─────────────────────────────────────────────┤│
│         │ │ [Thumbnail] Advanced Machine Learning       ││
│         │ │ Instructor: Bob Johnson                     ││
│         │ │ Submitted: 5 days ago · Category: AI/ML     ││
│         │ │ 5 sections · 25 lessons · 10 hours          ││
│         │ │ [Review Course]                             ││
│         │ └─────────────────────────────────────────────┘│
│         │ [Pagination]                                  │
└─────────────────────────────────────────────────────────┘
```

**Course Review Screen:**

```
┌─────────────────────────────────────────────────────────┐
│ ← Back to Course Approval                               │
├─────────────────────────────────────────────────────────┤
│ Course Review: Introduction to Python                   │
│ Instructor: Jane Smith · Submitted: Nov 25, 2026        │
├─────────────────────────────────────────────────────────┤
│ Course Details                                          │
│ ┌─────────────────────────────────────────────────────┐ │
│ │ [Thumbnail]  Title: Introduction to Python          │ │
│ │              Category: Programming > Python         │ │
│ │              Level: Beginner · Price: $49.99        │ │
│ │              3 sections · 15 lessons · 5 hours      │ │
│ │                                                     │ │
│ │ Description:                                        │ │
│ │ Learn Python programming from scratch...            │ │
│ └─────────────────────────────────────────────────────┘ │
│                                                         │
│ Curriculum Preview                                      │
│ ┌─────────────────────────────────────────────────────┐ │
│ │ Section 1: Introduction (3 lessons, 45 min)         │ │
│ │   • Lesson 1: Welcome (5:30) [Preview Video]        │ │
│ │   • Lesson 2: Setup (12:15) [Preview Video]         │ │
│ │   • Lesson 3: First Program (27:45) [Preview]       │ │
│ │                                                     │ │
│ │ Section 2: Variables and Data Types (5 lessons...)  │ │
│ │   • ...                                             │ │
│ └─────────────────────────────────────────────────────┘ │
│                                                         │
│ Quality Checklist                                       │
│ ☑ Course has clear title and description               │
│ ☑ Thumbnail image uploaded (1280×720)                  │
│ ☑ At least 3 sections with 5+ lessons                  │
│ ☑ Minimum duration: 30 minutes (5:00:00)               │
│ ☑ All videos processed successfully                    │
│ ☑ Appropriate category and level selected              │
│ ☐ Content quality acceptable (manual check)            │
│ ☐ No inappropriate or copyrighted content              │
│                                                         │
│ Admin Decision                                          │
│ ┌─────────────────────────────────────────────────────┐ │
│ │ ○ Approve Course                                    │ │
│ │   Course will be published and visible to students. │ │
│ │                                                     │ │
│ │ ○ Reject Course                                     │ │
│ │   Rejection Reason * (shown to instructor):         │ │
│ │   ┌───────────────────────────────────────────────┐ │ │
│ │   │ Please improve video quality in Section 2...  │ │ │
│ │   └───────────────────────────────────────────────┘ │ │
│ └─────────────────────────────────────────────────────┘ │
│                                                         │
│ [Cancel] [Submit Decision]                              │
└─────────────────────────────────────────────────────────┘
```

**Approval Confirmation:**

```
┌─────────────────────────────────────────────┐
│ ✅ Course Approved                          │
├─────────────────────────────────────────────┤
│ "Introduction to Python" has been approved  │
│ and published.                              │
│                                             │
│ • Course is now visible to students         │
│ • Instructor has been notified              │
│ • Status: Published                         │
│                                             │
│ [Close] [View Published Course]             │
└─────────────────────────────────────────────┘
```

**Reusable Components:**
- Workspace Sidebar
- Filter Tabs (Pending, Approved, Rejected)
- Course Card (admin variant)
- Checkbox (`.form-check`) for quality checklist
- Radio Button Group (approve/reject)
- Textarea (rejection reason)
- Modal Dialog (confirmation)
- Badge (status)
- Primary Button

**Viewports Required:** Desktop (primary), Tablet

---

### AW-NEW-03: Category & Tag Management

**Status:** Missing  
**Priority:** P1 — High  
**Related Requirements:**
- FR-CAT-05: Store categories and subcategories
- FR-ADM-03: Manage categories and subcategories
- FR-ADM-04: Manage tags

**Target Roles:** Admin (A)

**Proposed Layout:**

```
┌─────────────────────────────────────────────────────────┐
│ Sidebar │ Category & Tag Management                     │
│         ├───────────────────────────────────────────────┤
│         │ Tabs: [Categories] [Tags]                     │
│         ├───────────────────────────────────────────────┤
│         │ Categories                   [+ New Category]  │
│         │ ┌─────────────────────────────────────────────┐│
│         │ │ 📁 Web Development (45 courses) [Edit] [Del]││
│         │ │    ├─ JavaScript (20 courses)  [Edit] [Del]││
│         │ │    ├─ HTML/CSS (15 courses)    [Edit] [Del]││
│         │ │    └─ React (10 courses)       [Edit] [Del]││
│         │ │                                             ││
│         │ │ 📁 Data Science (30 courses)   [Edit] [Del]││
│         │ │    ├─ Python (18 courses)      [Edit] [Del]││
│         │ │    ├─ R (8 courses)            [Edit] [Del]││
│         │ │    └─ SQL (4 courses)          [Edit] [Del]││
│         │ │                                             ││
│         │ │ 📁 Design (12 courses)         [Edit] [Del]││
│         │ │    ├─ UI/UX (8 courses)        [Edit] [Del]││
│         │ │    └─ Figma (4 courses)        [Edit] [Del]││
│         │ └─────────────────────────────────────────────┘│
└─────────────────────────────────────────────────────────┘
```

**Add/Edit Category Dialog:**

```
┌─────────────────────────────────────────────┐
│ Add Category                           [×]  │
├─────────────────────────────────────────────┤
│ Category Name *                             │
│ [Web Development_____________]              │
│                                             │
│ Parent Category (Optional)                  │
│ [None ▾] (or select parent for subcategory) │
│                                             │
│ Description                                 │
│ ┌─────────────────────────────────────────┐ │
│ │ Courses covering web development...     │ │
│ └─────────────────────────────────────────┘ │
│                                             │
│ Icon/Slug (Optional)                        │
│ [web-development_____________]              │
│                                             │
│ [Cancel] [Save Category]                    │
└─────────────────────────────────────────────┘
```

**Tags Tab:**

```
┌─────────────────────────────────────────────────────────┐
│ Tags                                      [+ New Tag]    │
│ [Search tags...]                                        │
├─────────────────────────────────────────────────────────┤
│ ┌─────────────────────────────────────────────────────┐ │
│ │ Tag Name         Courses  Actions                   │ │
│ │ Beginner         150      [Edit] [Delete]           │ │
│ │ Advanced         75       [Edit] [Delete]           │ │
│ │ Hands-on         60       [Edit] [Delete]           │ │
│ │ Project-based    45       [Edit] [Delete]           │ │
│ │ Certification    30       [Edit] [Delete]           │ │
│ │ ...                                                 │ │
│ └─────────────────────────────────────────────────────┘ │
│ [Pagination]                                            │
└─────────────────────────────────────────────────────────┘
```

**Reusable Components:**
- Workspace Sidebar
- Tab Navigation
- Tree View (categories/subcategories)
- Data Table (tags)
- Modal Dialog (add/edit forms)
- Primary / Secondary Buttons
- Confirmation Dialog (delete)

**Viewports Required:** Desktop (primary), Tablet

---

### AW-NEW-04: Sales & Revenue Reports

**Status:** Missing (dashboard charts exist: 1:1413)  
**Priority:** P1 — High  
**Related Requirements:**
- FR-ADM-05: View sales reports
- FR-ADM-06: View revenue analytics
- FR-ANL-05: Revenue trends over time chart
- FR-ANL-06: Chart.js rendering

**Target Roles:** Admin (A)

**Proposed Layout:**

```
┌─────────────────────────────────────────────────────────┐
│ Sidebar │ Sales & Revenue Reports                       │
│         ├───────────────────────────────────────────────┤
│         │ [Last 30 Days ▾] [All Courses ▾]              │
│         ├───────────────────────────────────────────────┤
│         │ Key Metrics                                   │
│         │ ┌─────────┬─────────┬─────────┬──────────────┐│
│         │ │ $125K   │ 2,500   │ $50     │ $75K         ││
│         │ │ Revenue │ Sales   │ Avg Sale│ Instructor   ││
│         │ │         │         │         │ Payouts      ││
│         │ └─────────┴─────────┴─────────┴──────────────┘│
│         ├───────────────────────────────────────────────┤
│         │ Revenue Trend (Chart.js Line Chart)           │
│         │ ┌─────────────────────────────────────────────┐│
│         │ │       •                                     ││
│         │ │      ╱ ╲      •                             ││
│         │ │     •   ╲    ╱ ╲                            ││
│         │ │    ╱     ╲  •   ╲   •                       ││
│         │ │   •       ╲╱     ╲ ╱                        ││
│         │ │                   •                         ││
│         │ │ Jan  Feb  Mar  Apr  May  Jun                ││
│         │ └─────────────────────────────────────────────┘│
│         ├───────────────────────────────────────────────┤
│         │ Top Selling Courses (Chart.js Bar Chart)      │
│         │ ┌─────────────────────────────────────────────┐│
│         │ │ Intro to Web Dev     ███████████ $25K      ││
│         │ │ Advanced JS          █████████ $20K        ││
│         │ │ Python Masterclass   ███████ $15K          ││
│         │ │ React Fundamentals   ██████ $12K           ││
│         │ │ Data Science Bootcamp███ $8K               ││
│         │ └─────────────────────────────────────────────┘│
│         ├───────────────────────────────────────────────┤
│         │ Sales by Category (Chart.js Pie Chart)        │
│         │ ┌─────────────────────────────────────────────┐│
│         │ │        ╱╲                                   ││
│         │ │       │  │    40% Web Development          ││
│         │ │        ╲╱     30% Data Science             ││
│         │ │               20% Design                   ││
│         │ │               10% Other                    ││
│         │ └─────────────────────────────────────────────┘│
│         ├───────────────────────────────────────────────┤
│         │ Recent Transactions                           │
│         │ ┌─────────────────────────────────────────────┐│
│         │ │ Date      Student    Course      Amount    ││
│         │ │ Nov 27    John Doe   Intro Web   $49.99    ││
│         │ │ Nov 27    Jane Smith React Fund  $39.99    ││
│         │ │ ...                                         ││
│         │ │ [View All Transactions →]                   ││
│         │ └─────────────────────────────────────────────┘│
│         │                                               │
│         │ [Export Report (PDF)] [Export Data (CSV)]     │
└─────────────────────────────────────────────────────────┘
```

**Reusable Components:**
- Workspace Sidebar
- Dashboard Widget Cards
- Chart.js charts (line, bar, pie)
- Data Table
- Filter Dropdowns
- Primary Button (export)

**Viewports Required:** Desktop (primary), Tablet

---

### AW-NEW-05: Platform Settings

**Status:** Missing  
**Priority:** P2 — Medium  
**Related Requirements:**
- FR-ADM-07: Manage platform settings and configuration (Q-12: list unresolved)

**Target Roles:** Admin (A)

**Proposed Layout:**

```
┌─────────────────────────────────────────────────────────┐
│ Sidebar │ Platform Settings                             │
│         ├───────────────────────────────────────────────┤
│         │ Tabs: [General] [Payment] [Email] [Security]  │
│         ├───────────────────────────────────────────────┤
│         │ General Settings                              │
│         │ ┌─────────────────────────────────────────────┐│
│         │ │ Site Name                                   ││
│         │ │ [EduHub_____________________________]       ││
│         │ │                                             ││
│         │ │ Site Description                            ││
│         │ │ [Learn at your own pace_____________]       ││
│         │ │                                             ││
│         │ │ Contact Email                               ││
│         │ │ [support@eduhub.com_________________]       ││
│         │ │                                             ││
│         │ │ Timezone                                    ││
│         │ │ [UTC ▾]                                     ││
│         │ │                                             ││
│         │ │ Course Approval Required                    ││
│         │ │ ☑ Require admin approval before publishing  ││
│         │ │                                             ││
│         │ │ [Save Changes]                              ││
│         │ └─────────────────────────────────────────────┘│
│         │                                               │
│         │ Payment Settings                              │
│         │ ┌─────────────────────────────────────────────┐│
│         │ │ Stripe API Keys                             ││
│         │ │ Publishable Key: [pk_test_***___________]   ││
│         │ │ Secret Key: [sk_test_***_____________]      ││
│         │ │                                             ││
│         │ │ Commission Rate (%)                         ││
│         │ │ [30___] % (platform commission)             ││
│         │ │                                             ││
│         │ │ [Save Changes]                              ││
│         │ └─────────────────────────────────────────────┘│
└─────────────────────────────────────────────────────────┘
```

**Note:** Specific settings list is unresolved (Q-12). Proposed settings above are common platform configurations.

**Reusable Components:**
- Workspace Sidebar
- Tab Navigation
- Form Inputs (`.form-control`)
- Checkbox (`.form-check`)
- Select Dropdown (`.form-select`)
- Primary Button (Save)
- Alert (success/error messages)

**Viewports Required:** Desktop (primary), Tablet

---

## 6. Dialogs and Modals

### Dialog-01: Add to Cart Confirmation

**Status:** Missing  
**Priority:** P2 — Medium  
**Related Requirements:**
- FR-CART-01: Shopping cart for multiple courses

**Proposed Layout:**

```
┌─────────────────────────────────────────────┐
│ ✅ Added to Cart                            │
├─────────────────────────────────────────────┤
│ "Introduction to Web Development" has been  │
│ added to your cart.                         │
│                                             │
│ Cart Summary:                               │
│ 2 items · Total: $89.98                     │
│                                             │
│ [Continue Browsing] [Go to Cart]            │
└─────────────────────────────────────────────┘
```

---

### Dialog-02: Payment Processing

**Status:** Missing  
**Priority:** P1 — High  
**Related Requirements:**
- FR-PAY-01: Stripe payment processing
- FR-PAY-08: Payment confirmation

**Proposed Layout:**

**Processing:**
```
┌─────────────────────────────────────────────┐
│ Processing Payment...                       │
├─────────────────────────────────────────────┤
│ ⏳ Please wait while we process your payment│
│                                             │
│ [Loading spinner animation]                 │
│                                             │
│ Do not close this window.                   │
└─────────────────────────────────────────────┘
```

**Success:**
```
┌─────────────────────────────────────────────┐
│ ✅ Payment Successful!                      │
├─────────────────────────────────────────────┤
│ Your enrollment is complete.                │
│                                             │
│ You now have access to:                     │
│ • Introduction to Web Development           │
│ • Advanced JavaScript                       │
│                                             │
│ Receipt: #INV-12345                         │
│ [Download Receipt]                          │
│                                             │
│ [Start Learning]                            │
└─────────────────────────────────────────────┘
```

**Failure:**
```
┌─────────────────────────────────────────────┐
│ ❌ Payment Failed                           │
├─────────────────────────────────────────────┤
│ Your card was declined.                     │
│                                             │
│ Error: Insufficient funds                   │
│                                             │
│ [Try Different Payment Method] [Cancel]     │
└─────────────────────────────────────────────┘
```

---

### Dialog-03: Delete Confirmation (Generic)

**Status:** Template needed  
**Priority:** P2 — Medium  

**Proposed Layout:**

```
┌─────────────────────────────────────────────┐
│ ⚠️  Confirm Delete                          │
├─────────────────────────────────────────────┤
│ Are you sure you want to delete [item]?     │
│                                             │
│ This action cannot be undone.               │
│                                             │
│ [Cancel] [Delete]                           │
└─────────────────────────────────────────────┘
```

---

### Dialog-04: Video Player (Preview Lesson)

**Status:** Missing  
**Priority:** P2 — Medium  
**Related Requirements:**
- FR-CAT-07: Course detail with preview lessons

**Proposed Layout:**

```
┌─────────────────────────────────────────────────────────┐
│ Preview: Lesson 1 - Welcome                        [×]  │
├─────────────────────────────────────────────────────────┤
│ ┌─────────────────────────────────────────────────────┐ │
│ │                                                     │ │
│ │               [Video Player]                        │ │
│ │                                                     │ │
│ │               Video.js player                       │ │
│ │                                                     │ │
│ │               [Play/Pause] [Volume] [Fullscreen]    │ │
│ └─────────────────────────────────────────────────────┘ │
│                                                         │
│ Lesson 1: Welcome (5:30)                                │
│ This lesson introduces you to the course...             │
│                                                         │
│ [Enroll to watch full lesson]                           │
└─────────────────────────────────────────────────────────┘
```

---

### Dialog-05: Share Certificate

**Status:** Missing  
**Priority:** P2 — Medium  
**Related Requirements:**
- FR-CERT-05: Share certificate to LinkedIn

**Proposed Layout:**

```
┌─────────────────────────────────────────────┐
│ Share Certificate                      [×]  │
├─────────────────────────────────────────────┤
│ Share your achievement!                     │
│                                             │
│ [🔗 Copy Link]                              │
│ [📧 Email]                                  │
│ [💼 LinkedIn]                               │
│ [📱 Twitter]                                │
│ [📘 Facebook]                               │
│                                             │
│ Public Verification Link:                   │
│ https://eduhub.com/verify/ABC123XYZ         │
│ [Copy]                                      │
└─────────────────────────────────────────────┘
```

---

## 7. Responsive Viewport Gaps

**Missing Responsive Variants (Tablet: 768-834px, Mobile: 390px):**

### Public Website
- ✅ PW-NEW-02: Course Directory (Tablet/Mobile) — documented above
- PW-04: Course Detail Page responsive variants

### Student Workspace
- ✅ SW-NEW-01: Student Dashboard (Tablet/Mobile) — documented above
- SW-NEW-06: Grades and Submissions (Tablet/Mobile for 1:1752)
- SW-NEW-07: Certificates Archive (Tablet/Mobile for 1:4150)
- SW-NEW-08: Course Detail (Tablet/Mobile for 1:2191)
- SW-NEW-09: Discussion/Q&A (Tablet/Mobile for 1:3226, 1:3035)
- SW-NEW-10: Course Completion (Tablet/Mobile for 1:4619)

### Admin Workspace
- AW-NEW-01-05: All admin screens need tablet variants (mobile not critical for admin)

**General Responsive Strategy (reiterated):**
- **Sidebar:** Collapses to hamburger menu (offcanvas drawer)
- **Tables:** Become stacked cards on mobile
- **Multi-column layouts:** Stack vertically (1 column)
- **Touch targets:** Minimum 44×44px (WCAG 2.1 Level AAA)
- **Modals:** Full-screen on mobile
- **Charts:** Responsive, may simplify data points on mobile
- **Typography:** Slightly larger base font on mobile (16px min)

---

## 8. State Variations

### Loading States

**Components Requiring Loading States:**
- Course directory (skeleton cards while fetching)
- Dashboard widgets (skeleton cards)
- Video player (buffering spinner)
- File upload (progress bar)
- Form submission (button loading state)
- Table data (skeleton rows)
- Charts (loading placeholder)

**Example: Course Card Skeleton**

```
┌─────────────────────┐
│ ░░░░░░░░░░░░░░░░    │ (animated shimmer)
│ ░░░░░░░░░░░░░░░░    │
│ ░░░░░░ ░░░░░        │
│ ░░░░░ ░░░░░░        │
└─────────────────────┘
```

**Example: Button Loading State**

```
[⏳ Processing...] (disabled, with spinner)
```

---

### Empty States

**Components Requiring Empty States:**
- Course directory (no courses found)
- Dashboard (no enrolled courses)
- Purchase history (no purchases)
- Q&A (no questions)
- Announcements (no announcements)
- Certificates (no certificates earned)
- Cart (empty cart)
- Search results (no results)

**Example: Empty Course List**

```
┌─────────────────────────────────────────────┐
│                                             │
│           📚 No Courses Found               │
│                                             │
│   We couldn't find any courses matching     │
│   your search criteria.                     │
│                                             │
│   [Clear Filters] [Browse All Courses]      │
│                                             │
└─────────────────────────────────────────────┘
```

**Example: Empty Cart**

```
┌─────────────────────────────────────────────┐
│                                             │
│           🛒 Your Cart is Empty             │
│                                             │
│   Start learning today! Browse courses and  │
│   add them to your cart.                    │
│                                             │
│   [Browse Courses]                          │
│                                             │
└─────────────────────────────────────────────┘
```

---

### Error States

**Components Requiring Error States:**
- Form validation errors (inline and summary)
- File upload errors (size, type, failed upload)
- Payment errors (card declined, network error)
- Video playback errors (not found, unsupported format)
- Network errors (failed to load data)
- Authentication errors (invalid credentials)
- Authorization errors (access denied)

**Example: Form Validation Error**

```
┌─────────────────────────────────────────────┐
│ ❌ Please correct the following errors:     │
│ • Email is required                         │
│ • Password must be at least 8 characters    │
└─────────────────────────────────────────────┘

Email *
[________________________] (red border)
⚠️ Email is required

Password *
[________________________] (red border)
⚠️ Password must be at least 8 characters
```

**Example: Page-Level Error**

```
┌─────────────────────────────────────────────┐
│                                             │
│           ⚠️  Error Loading Page            │
│                                             │
│   We couldn't load this page. Please try    │
│   again or contact support if the problem   │
│   persists.                                 │
│                                             │
│   Error: 500 Internal Server Error          │
│                                             │
│   [Try Again] [Go Home]                     │
│                                             │
└─────────────────────────────────────────────┘
```

---

### Success States

**Components Requiring Success States:**
- Form submission confirmation (account created, settings saved)
- Payment confirmation (enrollment successful)
- Review submission (review posted)
- File upload success (video uploaded)
- Course published (instructor notification)
- Announcement posted (success message)

**Example: Success Toast**

```
┌─────────────────────────────────────────────┐
│ ✅ Settings saved successfully!        [×]  │
└─────────────────────────────────────────────┘
(Auto-dismiss after 5 seconds)
```

**Example: Success Page**

```
┌─────────────────────────────────────────────┐
│                                             │
│           ✅ Account Created!               │
│                                             │
│   Welcome to EduHub! Your account has been  │
│   created successfully.                     │
│                                             │
│   [Start Browsing Courses]                  │
│                                             │
└─────────────────────────────────────────────┘
```

---

## Summary Statistics

### Missing Screens by Priority

| Priority | Count | Category |
|----------|-------|----------|
| **P0 — Critical** | 7 | Instructor workspace (dashboard, builder, video upload, quiz authoring, analytics), Course approval, Quiz taking |
| **P1 — High** | 11 | Course detail, Review submission, Purchase history, Notes/bookmarks, User management, Q&A management, Announcements, Category management, Sales reports, Payment dialogs |
| **P2 — Medium** | 15+ | Responsive variants (10 screens × tablet/mobile), Settings, Generic dialogs, Role selection |
| **P3 — Low** | Various | Advanced filters, Export features, Preference screens |

**Total Identified Gaps:** 33+ distinct missing screens/features

---

### Missing Screens by Role

| Role | Missing Screens | Priority |
|------|-----------------|----------|
| **Guest/Public** | Course detail (unauthenticated), Responsive variants (2) | P1, P2 |
| **Student** | Review submission, Purchase history, Notes/Bookmarks, Quiz taking, Responsive variants (5) | P0-P2 |
| **Instructor** | Dashboard, Course builder, Video upload, Quiz authoring, Analytics, Q&A management, Announcements (7 major screens) | P0-P1 |
| **Admin** | User management detail, Course approval UI, Category/tag CRUD, Sales reports detail, Platform settings (5 major screens) | P0-P2 |

**Critical Finding:** Instructor workspace has the largest gap (7 major missing screens, all P0-P1 priority).

---

## Recommended Design Sequence

### Phase 1: Critical Blockers (Implement First)
1. IW-NEW-02: Course Builder (P0)
2. IW-NEW-03: Video Upload Interface (P0)
3. IW-NEW-04: Quiz Authoring Interface (P0)
4. SW-NEW-05: Quiz Taking Interface (P0)
5. IW-NEW-01: Instructor Dashboard (P0)
6. AW-NEW-02: Course Approval Workflow (P0)
7. IW-NEW-05: Course Analytics Dashboard (P0)

**Rationale:** These 7 screens unblock core instructor and quiz functionality (26+ Must requirements).

---

### Phase 2: High-Priority Enhancements
1. PW-NEW-01: Course Detail Page (Unauthenticated) (P1)
2. SW-NEW-02: Review Submission Form (P1)
3. SW-NEW-03: Purchase History (P1)
4. SW-NEW-04: Notes and Bookmarks (P1)
5. IW-NEW-06: Q&A Management Panel (P1)
6. IW-NEW-07: Announcement Management (P1)
7. AW-NEW-01: User Management (P1)
8. AW-NEW-03: Category & Tag Management (P1)
9. AW-NEW-04: Sales & Revenue Reports (P1)
10. Dialog-02: Payment Processing States (P1)

**Rationale:** Complete remaining Must requirements and essential workflows.

---

### Phase 3: Responsive Coverage (Before Production)
1. PW-NEW-02: Course Directory (Tablet/Mobile)
2. SW-NEW-01: Student Dashboard (Tablet/Mobile)
3. SW-NEW-06-10: Student workspace responsive variants (5 screens)
4. Admin responsive variants (tablet only, 5 screens)

**Rationale:** Meet CLAUDE.md requirement for desktop/tablet/mobile support.

---

### Phase 4: Polish & Completion
1. AU-NEW-01: Role Selection (P2, pending Q-07 resolution)
2. AW-NEW-05: Platform Settings (P2)
3. Dialog-01, 03-05: Supporting dialogs (P2)
4. All loading/empty/error/success states (P2)

---

## Design Consistency Checklist

When designing missing screens, ensure:

**Visual Consistency:**
- ✅ Use design tokens from `design-tokens.md` (8px border radius, Inter font, #5B50E8 primary)
- ✅ Follow component patterns from `component-library.md`
- ✅ Match existing color palette and typography scale
- ✅ Use consistent spacing (8px base unit)
- ✅ Apply consistent shadow/elevation system

**Component Reuse:**
- ✅ Reuse documented components (buttons, cards, forms, navigation)
- ✅ Create new components only when necessary
- ✅ Document new components in `component-library.md`

**Responsive Design:**
- ✅ Design for desktop (1440px), tablet (768-834px), mobile (390px)
- ✅ Use Bootstrap 5 breakpoints
- ✅ Ensure touch-friendly targets (44×44px minimum)
- ✅ Test responsive behavior in browser

**Accessibility:**
- ✅ WCAG 2.2 AA compliance
- ✅ Sufficient color contrast (4.5:1 minimum for text)
- ✅ Keyboard navigation support
- ✅ Screen reader compatibility (ARIA labels, semantic HTML)
- ✅ Focus visible indicators

**States:**
- ✅ Design default, hover, focus, active, disabled states
- ✅ Include loading, empty, error, success variations
- ✅ Show validation states (valid, invalid, warning)

**Bootstrap 5 Integration:**
- ✅ Use Bootstrap classes where possible
- ✅ Override with custom CSS only when necessary
- ✅ Follow Bootstrap naming conventions
- ✅ Leverage Bootstrap JavaScript components

---

## Notes

- **Out-of-scope features:** Pricing/subscription (PW-08-10), Live classes (SW-10), Assignment portal (AP-01) remain unresolved. Do not design until scope confirmed.
- **Unresolved questions:** Role selection workflow (Q-07), retake policy (Q-02), review eligibility (Q-03), and others documented in `assumptions-and-questions.md` may affect final designs.
- **Implementation order:** Follow recommended design sequence above to unblock development work efficiently.
- **Design validation:** Each missing screen should be reviewed against its related requirements before implementation.
- **Figma sync:** Once designed, add screens to Figma file (rIcoWLJU7zcDSsrV9ME6Jf) and update `figma-screen-inventory.md`.

---

## Change Log

| Date | Change | Author |
|------|--------|--------|
| 2026-11-27 | Initial missing screens documentation | Claude Code |

---

## Next Steps

1. **Prioritize Phase 1 designs** — Focus on 7 critical instructor/quiz screens
2. **Resolve open questions** — Confirm role selection, review eligibility, retake policy with stakeholders
3. **Create Figma designs** — Design missing screens in Figma following established design system
4. **Update screen inventory** — Add new screens to `figma-screen-inventory.md` after Figma creation
5. **Validate against requirements** — Cross-reference each design with related requirements
6. **Implementation handoff** — Provide designs to development team with component mapping

---

## Slice 6 — Cart, checkout status, orders and receipts (proposed designs)

**Status:** Proposed for implementation (Stripe Slice 6). Figma has no frames for these states, so they follow the existing workspace layout, `_Alert`, `_EmptyState`, `_LoadingState` and Bootstrap 5 components. Missing screens are not missing requirements (project CLAUDE.md). Confirm against Figma when frames exist.

**Source requirements:** FR-CART-01–03, FR-PAY-01, FR-PAY-09, plan §9, ADR-0009 amendment 8.

### S6-01 Cart (`/cart`, student workspace)
- **Populated:** table of lines (title, list price, discount, price paid, remove button). Unavailable lines show a warning badge and are excluded from totals. Totals: list, discount, total. Coupon form (code input, apply, remove). Primary button "Proceed to checkout".
- **Empty:** `_EmptyState` (`fa-cart-shopping`, "Your cart is empty", link to browse courses).
- **Error:** `_Alert` (danger) above the content, for example a failed checkout. The cart is unchanged.
- **Validation:** the coupon field shows the server message from `CouponResult`. No client-side price is trusted.

### S6-02 Add to cart (entry point)
- **Gap (documented):** no course catalog or course detail page exists in EduHub.Web yet. The plan's "add to cart on the course page" is provided on the not-enrolled course screen (`Qa/NotEnrolled`) as a POST form with antiforgery. When the catalog is built, the same POST moves to the course page.
- Success: flash "Course added to your cart." Already owned or own course: flash error. Already in cart: no-op with the same success message.

### S6-03 Checkout start (`POST /checkout`)
- Success: 303 See Other to the Stripe hosted page. No intermediate screen.
- Zero-total cart: order becomes Paid without Stripe, redirect to `/checkout/success?order={id}`.
- Failure (Stripe unavailable, outcome unknown, expired): redirect to `/cart` with `_Alert` danger. The cart is kept.

### S6-04 Checkout success and pending status (`/checkout/success?order={id}`)
- **Loading / pending (default on arrival):** `_LoadingState` with "Confirming your payment…" and a live region (`aria-live="polite"`).
- **Success (Paid):** `_Alert` success "Payment confirmed. You are enrolled." with links to the receipt and My courses.
- **Timeout (about 60 seconds, Pending):** message "Your payment is still being confirmed. You can check Orders shortly." with a retry button that restarts polling. The page does not claim success.
- **Failure (Expired or Refunded before confirmation):** `_Alert` danger "This checkout expired. Your cart is still saved." with link to cart.
- **Network failure while polling:** `_Alert` warning "We could not check the status. Retry" with retry button. Polling stops after three consecutive failures.
- Polling calls `GET /orders/{receipt}/status` every 2 seconds. Polling logic lives in `wwwroot/js/modules/checkout-status.js`.

### S6-05 Checkout cancel (`/checkout/cancel?order={id}`)
- `_Alert` info "Payment was cancelled. Nothing was charged and your cart is unchanged." with "Back to cart". The order remains Pending until it expires.

### S6-06 Orders list (`/orders?page={n}`)
- **Populated:** table with receipt number, date, status badge, total, refunded amount, receipt link. Pager with Previous and Next (`nav` with `aria-label`).
- **Empty:** `_EmptyState` (`fa-receipt`, "No orders yet", link to cart).
- Status badges: Pending (secondary), Paid (success), Expired (secondary), Refunded (danger), Partially refunded (warning). Text is always shown, not colour alone (WCAG 2.2 AA).

### S6-07 Receipt (`/orders/{receipt}`)
- Header: receipt number, order date, paid date, status badge.
- Lines: course title (removed courses still show, marked "Course no longer available"), list price, discount, price paid.
- Totals: list, discount, total, refunded, net.
- **Refund status block:** shown when refunded > 0. Full refund: "Refunded in full on …". Partial: "Partially refunded: amount". Enrolment revoked note for full refunds.
- Print: `@media print` styles hide navigation and buttons. Browser print produces the receipt.
- Unknown or other student's receipt: 404.

### Accessibility and responsiveness (all Slice 6 screens)
- Desktop (1440), tablet (768), mobile (390): tables switch to stacked `table-responsive` wrappers; buttons remain full width on mobile.
- Focus order follows reading order; live region announces status changes once per change, not per poll.
- All icons are decorative (`aria-hidden="true"`) unless a text label is absent.
