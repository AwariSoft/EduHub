# Responsive Design Guidelines

## Overview

This document defines responsive behavior standards for the EduHub platform using Bootstrap 5's responsive framework. Guidelines cover navigation patterns, layout transformations, component adaptations, and accessibility requirements across desktop, tablet, and mobile viewports.

**Last Updated:** 2026-11-27  
**Figma Source:** rIcoWLJU7zcDSsrV9ME6Jf  
**Framework:** Bootstrap 5.3+ with custom CSS  
**Accessibility Target:** WCAG 2.2 AA

---

## Table of Contents

1. [Viewport Strategy](#1-viewport-strategy)
2. [Navigation Patterns](#2-navigation-patterns)
3. [Sidebar Behavior](#3-sidebar-behavior)
4. [Grid and Layout](#4-grid-and-layout)
5. [Card Components](#5-card-components)
6. [Dashboard Widgets](#6-dashboard-widgets)
7. [Tables and Data Display](#7-tables-and-data-display)
8. [Forms and Input](#8-forms-and-input)
9. [Dialogs and Modals](#9-dialogs-and-modals)
10. [Video Learning Interface](#10-video-learning-interface)
11. [Accessibility Requirements](#11-accessibility-requirements)
12. [Implementation Checklist](#12-implementation-checklist)

---

## 1. Viewport Strategy

### Bootstrap 5 Breakpoints

| Breakpoint | Min Width | Max Width | Target Device | Figma Evidence |
|------------|-----------|-----------|---------------|----------------|
| **xs** (default) | 0px | 575px | Mobile portrait | 390px screens exist |
| **sm** | 576px | 767px | Mobile landscape | — |
| **md** | 768px | 991px | Tablet portrait | 768px, 834px screens exist |
| **lg** | 992px | 1199px | Tablet landscape / Small desktop | — |
| **xl** | 1200px | 1399px | Desktop | — |
| **xxl** | 1400px+ | — | Large desktop | 1440px screens exist |

### Primary Design Targets

**Desktop First Approach:**  
Most EduHub screens are designed desktop-first (1440px). Responsive adaptations scale down to tablet and mobile.

**Figma Responsive Coverage:**

| Screen Category | Desktop (1440px) | Tablet (768-834px) | Mobile (390px) | Coverage |
|-----------------|------------------|--------------------|----------------|----------|
| **Public Website** | ✅ 5 screens | ✅ 4 screens | ✅ 4 screens | **100%** Complete |
| **Authentication** | ✅ 6 screens | ✅ 6 screens | ✅ 6 screens | **100%** Complete |
| **Enrollment/Payment** | ✅ 4 screens | ✅ 4 screens | ✅ 4 screens | **100%** Complete |
| **Student Workspace** | ✅ 9 screens | ⚠️ 2 screens | ⚠️ 3 screens | **50%** Partial |
| **Admin Workspace** | ✅ 1 screen | ❌ 0 screens | ❌ 0 screens | **33%** Desktop only |
| **Instructor Workspace** | ❌ 0 screens | ❌ 0 screens | ❌ 0 screens | **0%** Missing |

**Legend:**
- ✅ **Actual Figma responsive variant exists** — implement from design
- ⚠️ **Partial coverage** — some screens have responsive variants, others do not
- ❌ **No Figma design** — apply proposed responsive patterns from this document

---

## 2. Navigation Patterns

### 2.1 Public Website Header

**Component:** `_PublicHeader.cshtml`

**Desktop (≥992px):**
```
┌─────────────────────────────────────────────────────────┐
│ [Logo] Browse Courses  About  Pricing  |  Sign In  Sign Up │
└─────────────────────────────────────────────────────────┘
```

**Figma Evidence:** ✅ Observed in Landing page (1:6387), About (1:7116), Pricing (1:2470)

**Behavior:**
- Full horizontal navigation visible
- Logo left-aligned
- Navigation links center or left-aligned
- Auth CTAs (Sign In, Sign Up) right-aligned
- Fixed or sticky positioning at top
- Min height: 64px (proposed)

**Tablet (768px-991px):**
```
┌─────────────────────────────────────────────┐
│ [Logo]  Browse  About  Pricing  |  Sign In  │
│                                  [Sign Up]  │
└─────────────────────────────────────────────┘
```

**Figma Evidence:** ⚠️ Partial — tablet variants exist for Landing (1:4927), About (1:7318), but header behavior not explicitly shown

**Behavior:**
- Condense navigation spacing
- Reduce logo size slightly
- Keep main links visible
- Stack or inline CTAs based on space

**Mobile (<768px):**
```
┌───────────────────────┐
│ ☰  [Logo]  [Sign In]  │
└───────────────────────┘
```

**Figma Evidence:** ⚠️ Partial — mobile variants exist for Landing (1:5656), About (1:7521)

**Behavior:**
- Hamburger menu icon (☰) left side
- Logo center or left of center
- Single CTA (Sign In) visible, Sign Up in menu
- Offcanvas drawer for navigation (see 2.3)
- Touch-friendly height: 56px minimum

**Bootstrap Implementation:**
```html
<nav class="navbar navbar-expand-lg navbar-light bg-white sticky-top">
  <div class="container-fluid">
    <button class="navbar-toggler" type="button" 
            data-bs-toggle="offcanvas" 
            data-bs-target="#publicNavMenu"
            aria-controls="publicNavMenu" 
            aria-expanded="false" 
            aria-label="Toggle navigation">
      <span class="navbar-toggler-icon"></span>
    </button>
    
    <a class="navbar-brand mx-lg-0 mx-auto" href="/">
      EduHub
    </a>
    
    <div class="d-lg-none">
      <a href="/signin" class="btn btn-outline-primary btn-sm">Sign In</a>
    </div>
    
    <div class="collapse navbar-collapse d-none d-lg-block" id="navbarNav">
      <ul class="navbar-nav me-auto">
        <li class="nav-item"><a class="nav-link" href="/courses">Browse Courses</a></li>
        <li class="nav-item"><a class="nav-link" href="/about">About</a></li>
        <li class="nav-item"><a class="nav-link" href="/pricing">Pricing</a></li>
      </ul>
      <div class="d-flex gap-2">
        <a href="/signin" class="btn btn-outline-primary">Sign In</a>
        <a href="/signup" class="btn btn-primary">Sign Up</a>
      </div>
    </div>
  </div>
</nav>

<!-- Offcanvas menu for mobile -->
<div class="offcanvas offcanvas-start" tabindex="-1" 
     id="publicNavMenu" aria-labelledby="publicNavMenuLabel">
  <div class="offcanvas-header">
    <h5 class="offcanvas-title" id="publicNavMenuLabel">Menu</h5>
    <button type="button" class="btn-close" 
            data-bs-dismiss="offcanvas" aria-label="Close"></button>
  </div>
  <div class="offcanvas-body">
    <ul class="navbar-nav">
      <li class="nav-item"><a class="nav-link" href="/courses">Browse Courses</a></li>
      <li class="nav-item"><a class="nav-link" href="/about">About</a></li>
      <li class="nav-item"><a class="nav-link" href="/pricing">Pricing</a></li>
      <li class="nav-item mt-3"><a class="nav-link" href="/signin">Sign In</a></li>
      <li class="nav-item"><a class="nav-link" href="/signup">Sign Up</a></li>
    </ul>
  </div>
</div>
```

**Accessibility:**
- Semantic `<nav>` element with `role="navigation"`
- `aria-expanded` state on hamburger toggle
- `aria-controls` links toggle to offcanvas ID
- `aria-label` describes toggle purpose
- Focus trap within offcanvas when open
- Keyboard navigation: Tab through links, Escape closes offcanvas

---

### 2.2 Workspace Sidebar Navigation

**Component:** `_WorkspaceSidebar.cshtml` (Student, Instructor, Admin variants)

**Desktop (≥992px):**
```
┌─────────────┬──────────────────────────────────────┐
│ [Logo]      │ Main Content Area                    │
│             │                                      │
│ Dashboard   │                                      │
│ My Courses  │                                      │
│ Certificates│                                      │
│ Profile     │                                      │
│             │                                      │
│ [Sign Out]  │                                      │
└─────────────┴──────────────────────────────────────┘
```

**Figma Evidence:** ✅ Observed in Student dashboard (1:306), Admin dashboard (1:1413), Assignment portal (1:1140)

**Behavior:**
- Fixed left sidebar, 200-240px width
- Full viewport height
- Persistent visibility
- Vertical navigation links
- Logo at top
- Sign out at bottom
- Active link highlighted with primary color

**Tablet (768px-991px):**
```
┌──────────────────────────────────────────────┐
│ ☰  [Logo]  [Profile Icon]                   │
├──────────────────────────────────────────────┤
│ Main Content (Full Width)                    │
│                                              │
└──────────────────────────────────────────────┘
```

**Figma Evidence:** ❌ **Proposed pattern** — tablet workspace variants are limited

**Behavior:**
- Sidebar collapses to offcanvas drawer
- Top bar with hamburger menu (☰), logo, profile icon
- Full-width content area
- Offcanvas opens from left on hamburger click
- Drawer overlay with close button

**Mobile (<768px):**
```
┌──────────────────────┐
│ ☰  [Logo]  [👤]      │
├──────────────────────┤
│ Content              │
│ (Full Width)         │
└──────────────────────┘
```

**Figma Evidence:** ❌ **Proposed pattern** — most workspace screens lack mobile designs

**Behavior:**
- Identical to tablet: offcanvas drawer
- Touch-optimized drawer width: 280px
- Swipe gesture to open/close (optional enhancement)
- Backdrop overlay when open

**Bootstrap Implementation:**
```html
<!-- Desktop Sidebar (≥992px) -->
<div class="d-none d-lg-flex flex-column sidebar-workspace">
  <div class="sidebar-header p-3">
    <a href="/student/dashboard" class="navbar-brand">EduHub</a>
  </div>
  <nav class="sidebar-nav flex-grow-1">
    <ul class="nav flex-column">
      <li class="nav-item">
        <a class="nav-link active" href="/student/dashboard">
          <i class="bi bi-house-door"></i> Dashboard
        </a>
      </li>
      <li class="nav-item">
        <a class="nav-link" href="/student/courses">
          <i class="bi bi-book"></i> My Courses
        </a>
      </li>
      <!-- More nav items -->
    </ul>
  </nav>
  <div class="sidebar-footer p-3">
    <a href="/signout" class="btn btn-outline-secondary w-100">Sign Out</a>
  </div>
</div>

<!-- Mobile/Tablet Top Bar (<992px) -->
<div class="d-lg-none navbar navbar-light bg-white border-bottom">
  <button class="navbar-toggler" type="button" 
          data-bs-toggle="offcanvas" 
          data-bs-target="#workspaceSidebar"
          aria-controls="workspaceSidebar">
    <span class="navbar-toggler-icon"></span>
  </button>
  <a class="navbar-brand mx-auto" href="/student/dashboard">EduHub</a>
  <a href="/student/profile" class="btn btn-link">
    <i class="bi bi-person-circle fs-4"></i>
  </a>
</div>

<!-- Offcanvas Sidebar for Mobile/Tablet -->
<div class="offcanvas offcanvas-start d-lg-none" tabindex="-1" 
     id="workspaceSidebar" aria-labelledby="workspaceSidebarLabel">
  <div class="offcanvas-header">
    <h5 class="offcanvas-title" id="workspaceSidebarLabel">Navigation</h5>
    <button type="button" class="btn-close" 
            data-bs-dismiss="offcanvas" aria-label="Close"></button>
  </div>
  <div class="offcanvas-body p-0">
    <!-- Same nav structure as desktop sidebar -->
    <nav class="sidebar-nav">
      <ul class="nav flex-column">
        <!-- Nav items -->
      </ul>
    </nav>
    <div class="sidebar-footer p-3 border-top">
      <a href="/signout" class="btn btn-outline-secondary w-100">Sign Out</a>
    </div>
  </div>
</div>
```

**CSS (Custom):**
```css
.sidebar-workspace {
  width: 240px;
  height: 100vh;
  position: fixed;
  top: 0;
  left: 0;
  background: var(--bs-light);
  border-right: 1px solid var(--bs-border-color);
  z-index: 1000;
}

.sidebar-nav .nav-link {
  padding: 0.75rem 1rem;
  color: var(--bs-body-color);
  border-left: 3px solid transparent;
  transition: all 0.2s;
}

.sidebar-nav .nav-link:hover {
  background: rgba(0, 0, 0, 0.05);
}

.sidebar-nav .nav-link.active {
  color: var(--bs-primary);
  background: rgba(91, 80, 232, 0.1);
  border-left-color: var(--bs-primary);
  font-weight: 600;
}

@media (min-width: 992px) {
  .main-content {
    margin-left: 240px;
  }
}
```

**Accessibility:**
- `aria-current="page"` on active link
- Keyboard navigation: Tab through links
- Focus visible indicators (2px outline, 4.5:1 contrast)
- Offcanvas focus trap on mobile/tablet
- Skip link: "Skip to main content" bypasses sidebar

---

### 2.3 Offcanvas Drawer Pattern

**Purpose:** Mobile/tablet navigation drawer for sidebar and filter panels.

**Figma Evidence:** ❌ **Proposed pattern** — standard Bootstrap 5 mobile navigation

**Trigger Points:**
- Workspace sidebar on mobile/tablet (<992px)
- Filter panels on course directory, search results
- Mobile hamburger menus

**Behavior:**
- Slides in from left (navigation) or right (filters)
- Overlay backdrop (semi-transparent black, 50% opacity)
- Close button (×) in header
- Swipe to dismiss (optional enhancement)
- Body scroll locked when open
- Escape key closes drawer

**Bootstrap Implementation:**
```html
<div class="offcanvas offcanvas-start" tabindex="-1" 
     id="sidebarMenu" aria-labelledby="sidebarMenuLabel">
  <div class="offcanvas-header">
    <h5 class="offcanvas-title" id="sidebarMenuLabel">Menu</h5>
    <button type="button" class="btn-close" 
            data-bs-dismiss="offcanvas" aria-label="Close"></button>
  </div>
  <div class="offcanvas-body">
    <!-- Content -->
  </div>
</div>
```

**Accessibility:**
- `role="dialog"` (implicit on `.offcanvas`)
- `aria-modal="true"` (implicit)
- `aria-labelledby` references title ID
- Focus trap: Tab cycles within drawer
- Escape key dismisses
- Backdrop click dismisses (unless `data-bs-backdrop="static"`)
- Announced by screen readers: "Dialog opened: [Title]"

---

## 3. Sidebar Behavior

### 3.1 Course Curriculum Sidebar (Course Player)

**Component:** `_CourseCurriculum.cshtml` in course player

**Desktop (≥992px):**
```
┌─────────────┬──────────────────────────────────────┐
│ Curriculum  │ Video Player Area                    │
│ ▼ Section 1 │                                      │
│   Lesson 1  │                                      │
│   Lesson 2  │                                      │
│ ▼ Section 2 │ Tabs: Overview | Notes | Q&A        │
│   Lesson 3  │                                      │
└─────────────┴──────────────────────────────────────┘
```

**Figma Evidence:** ✅ Observed in Course player desktop (33:2)

**Behavior:**
- Fixed left sidebar, ~280px width
- Scrollable content (overflow-y: auto)
- Expandable/collapsible sections
- Active lesson highlighted
- Progress indicators (checkmarks for completed)

**Tablet (768px-991px):**
```
┌──────────────────────────────────────────────┐
│ [≡ Curriculum]  Lesson Title                 │
├──────────────────────────────────────────────┤
│ Video Player (Full Width)                    │
│                                              │
├──────────────────────────────────────────────┤
│ Tabs: Overview | Notes | Q&A                 │
└──────────────────────────────────────────────┘
```

**Figma Evidence:** ✅ Observed in Course player tablet (33:472)

**Behavior:**
- Curriculum collapses to offcanvas (left drawer)
- Top bar shows current lesson title
- Button to open curriculum drawer
- Video takes full width

**Mobile (<768px):**
```
┌──────────────────────┐
│ [≡] Lesson Title     │
├──────────────────────┤
│ Video Player         │
│ (Full Width)         │
├──────────────────────┤
│ Tabs (Swipeable)     │
└──────────────────────┘
```

**Figma Evidence:** ✅ Observed in Course player mobile (33:907)

**Behavior:**
- Same as tablet: offcanvas drawer
- Tabs may become dropdown or horizontal swipe
- Compact spacing

**Implementation:**
```html
<!-- Desktop Sidebar (≥992px) -->
<div class="d-none d-lg-block course-sidebar">
  <h5 class="p-3 border-bottom">Course Curriculum</h5>
  <div class="curriculum-list">
    @foreach (var section in Model.Sections) {
      <div class="curriculum-section">
        <button class="section-toggle w-100" data-bs-toggle="collapse" 
                data-bs-target="#section-@section.Id">
          <i class="bi bi-chevron-down"></i> @section.Title
        </button>
        <div class="collapse show" id="section-@section.Id">
          <ul class="lesson-list">
            @foreach (var lesson in section.Lessons) {
              <li class="@(lesson.IsActive ? "active" : "")">
                <a href="/course/@Model.CourseId/lesson/@lesson.Id">
                  @if (lesson.IsCompleted) { <i class="bi bi-check-circle"></i> }
                  @lesson.Title
                  <span class="duration">@lesson.Duration</span>
                </a>
              </li>
            }
          </ul>
        </div>
      </div>
    }
  </div>
</div>

<!-- Mobile/Tablet: Offcanvas Curriculum (<992px) -->
<div class="d-lg-none navbar navbar-light bg-white border-bottom">
  <button class="btn btn-link" data-bs-toggle="offcanvas" 
          data-bs-target="#curriculumDrawer">
    <i class="bi bi-list fs-4"></i>
  </button>
  <span class="navbar-text">@Model.CurrentLesson.Title</span>
</div>

<div class="offcanvas offcanvas-start d-lg-none" tabindex="-1" 
     id="curriculumDrawer">
  <div class="offcanvas-header">
    <h5 class="offcanvas-title">Course Curriculum</h5>
    <button type="button" class="btn-close" data-bs-dismiss="offcanvas"></button>
  </div>
  <div class="offcanvas-body p-0">
    <!-- Same curriculum structure -->
  </div>
</div>
```

**Accessibility:**
- Keyboard navigation through lessons (Tab, Arrow keys)
- `aria-expanded` on section toggles
- `aria-current="true"` on active lesson
- Screen reader announces: "Lesson [X] of [Y], [duration]"

---

## 4. Grid and Layout

### 4.1 Bootstrap Grid System

**Container Widths:**
```css
/* Bootstrap 5 defaults */
.container {
  max-width: 540px;  /* sm */
  max-width: 720px;  /* md */
  max-width: 960px;  /* lg */
  max-width: 1140px; /* xl */
  max-width: 1320px; /* xxl */
}

.container-fluid {
  width: 100%;
  padding: 0 1rem;
}
```

**EduHub Convention:**
- Public pages: `.container` (centered, max 1320px)
- Workspace pages: `.container-fluid` with sidebar
- Full-bleed sections: `.container-fluid` with no padding

**Grid Columns:**
```html
<!-- Desktop: 3 columns, Tablet: 2 columns, Mobile: 1 column -->
<div class="row">
  <div class="col-12 col-md-6 col-lg-4">Card 1</div>
  <div class="col-12 col-md-6 col-lg-4">Card 2</div>
  <div class="col-12 col-md-6 col-lg-4">Card 3</div>
</div>

<!-- Desktop: 2 columns, Mobile: stacked -->
<div class="row">
  <div class="col-12 col-lg-8">Main Content</div>
  <div class="col-12 col-lg-4">Sidebar</div>
</div>
```

---

### 4.2 Course Directory Grid

**Component:** Course card grid on browse/search pages

**Desktop (≥1200px):**
```
┌─────────┬─────────┬─────────┬─────────┐
│ Course 1│ Course 2│ Course 3│ Course 4│  (4 columns)
└─────────┴─────────┴─────────┴─────────┘
┌─────────┬─────────┬─────────┬─────────┐
│ Course 5│ Course 6│ Course 7│ Course 8│
└─────────┴─────────┴─────────┴─────────┘
```

**Figma Evidence:** ✅ Observed in Course directory (1:2) — desktop layout shows 4-column grid

**Desktop (992px-1199px):**
```
┌─────────┬─────────┬─────────┐
│ Course 1│ Course 2│ Course 3│  (3 columns)
└─────────┴─────────┴─────────┘
```

**Tablet (768px-991px):**
```
┌─────────────┬─────────────┐
│ Course 1    │ Course 2    │  (2 columns)
└─────────────┴─────────────┘
┌─────────────┬─────────────┐
│ Course 3    │ Course 4    │
└─────────────┴─────────────┘
```

**Figma Evidence:** ❌ **Proposed pattern** — no tablet variant for course directory

**Mobile (<768px):**
```
┌─────────────────────┐
│ Course 1 (Full)     │  (1 column, stacked)
├─────────────────────┤
│ Course 2 (Full)     │
├─────────────────────┤
│ Course 3 (Full)     │
└─────────────────────┘
```

**Figma Evidence:** ❌ **Proposed pattern** — no mobile variant for course directory

**Implementation:**
```html
<div class="container">
  <div class="row g-4">
    @foreach (var course in Model.Courses) {
      <div class="col-12 col-md-6 col-lg-4 col-xl-3">
        @await Html.PartialAsync("_CourseCard", course)
      </div>
    }
  </div>
</div>
```

**CSS:**
```css
/* Gap utilities: g-4 = 1.5rem (24px) gap */
.row.g-4 {
  --bs-gutter-x: 1.5rem;
  --bs-gutter-y: 1.5rem;
}

/* Responsive adjustments */
@media (max-width: 767px) {
  .row.g-4 {
    --bs-gutter-y: 1rem; /* Reduce vertical gap on mobile */
  }
}
```

---

## 5. Card Components

### 5.1 Course Card

**Component:** `_CourseCard.cshtml`

**Desktop Card (280-320px wide):**
```
┌─────────────────────┐
│ [Course Thumbnail]  │
├─────────────────────┤
│ Course Title        │
│ Instructor Name     │
│ ⭐⭐⭐⭐☆ 4.5 (120) │
│ $49.99              │
└─────────────────────┘
```

**Figma Evidence:** ✅ Observed in Course directory cards

**Mobile Card (Full Width):**
```
┌───────────────────────────────┐
│ [Thumbnail]  Title            │
│              Instructor       │
│              ⭐ 4.5 · $49.99  │
└───────────────────────────────┘
```

**Behavior:**
- Desktop/tablet: Vertical card with thumbnail top
- Mobile: Horizontal card (thumbnail left, text right) OR vertical
- Hover state: Slight elevation increase (shadow)
- Thumbnail: 16:9 aspect ratio maintained
- Truncate long titles (2 lines max, ellipsis)

**Bootstrap Implementation:**
```html
<div class="card course-card h-100">
  <img src="@course.ThumbnailUrl" class="card-img-top" 
       alt="@course.Title" loading="lazy">
  <div class="card-body">
    <h5 class="card-title text-truncate-2">@course.Title</h5>
    <p class="card-text small text-muted mb-2">@course.InstructorName</p>
    <div class="d-flex align-items-center mb-2">
      <span class="text-warning me-1">⭐</span>
      <span class="small">@course.Rating.ToString("0.0")</span>
      <span class="small text-muted ms-1">(@course.ReviewCount)</span>
    </div>
    <div class="d-flex justify-content-between align-items-center">
      <span class="fw-bold text-primary">$@course.Price.ToString("0.00")</span>
      @if (course.DiscountPrice.HasValue) {
        <span class="text-muted text-decoration-line-through small">
          $@course.OriginalPrice.ToString("0.00")
        </span>
      }
    </div>
  </div>
</div>
```

**CSS:**
```css
.course-card {
  transition: box-shadow 0.2s, transform 0.2s;
  border-radius: 8px;
  overflow: hidden;
}

.course-card:hover {
  box-shadow: 0 4px 12px rgba(0, 0, 0, 0.15);
  transform: translateY(-2px);
}

.card-img-top {
  aspect-ratio: 16 / 9;
  object-fit: cover;
}

.text-truncate-2 {
  display: -webkit-box;
  -webkit-box-orient: vertical;
  -webkit-line-clamp: 2;
  overflow: hidden;
  line-height: 1.4;
  max-height: calc(1.4em * 2);
}

/* Mobile: Horizontal card variant (optional) */
@media (max-width: 575px) {
  .course-card-horizontal {
    display: flex;
    flex-direction: row;
  }
  
  .course-card-horizontal .card-img-top {
    width: 120px;
    flex-shrink: 0;
  }
}
```

**Accessibility:**
- Thumbnail alt text describes course subject
- Rating announced: "4.5 out of 5 stars, 120 reviews"
- Price and discount clearly distinguished
- Hover/focus states have 3:1 contrast ratio change
- Card is clickable link or button with full context

---

### 5.2 Dashboard Widget Cards

**Component:** Dashboard summary cards (stats, charts, activity feeds)

**Desktop (≥992px):**
```
┌──────────┬──────────┬──────────┬──────────┐
│ 450      │ $1,250   │ 4.8 ⭐   │ 65%      │  (4 columns)
│ Students │ Earnings │ Rating   │ Complete │
└──────────┴──────────┴──────────┴──────────┘
```

**Tablet (768px-991px):**
```
┌─────────────┬─────────────┐
│ 450         │ $1,250      │  (2 columns)
│ Students    │ Earnings    │
└─────────────┴─────────────┘
┌─────────────┬─────────────┐
│ 4.8 ⭐      │ 65%         │
│ Rating      │ Complete    │
└─────────────┴─────────────┘
```

**Mobile (<768px):**
```
┌─────────────────────┐
│ 450 Students        │  (1 column, stacked)
├─────────────────────┤
│ $1,250 Earnings     │
├─────────────────────┤
│ 4.8 ⭐ Rating       │
├─────────────────────┤
│ 65% Complete        │
└─────────────────────┘
```

**Figma Evidence:** ✅ Observed in Student dashboard (1:306), Admin dashboard (1:1413)

**Implementation:**
```html
<div class="row g-3 mb-4">
  <div class="col-12 col-sm-6 col-lg-3">
    <div class="card dashboard-widget">
      <div class="card-body">
        <div class="d-flex justify-content-between align-items-start">
          <div>
            <h3 class="mb-0">450</h3>
            <p class="text-muted small mb-0">Students</p>
          </div>
          <i class="bi bi-people fs-2 text-primary"></i>
        </div>
      </div>
    </div>
  </div>
  <!-- Repeat for other widgets -->
</div>
```

**Accessibility:**
- Stat value is `<h3>` or `<strong>` for screen reader emphasis
- Label describes the metric clearly
- Icon is decorative (`aria-hidden="true"`)
- Color not sole indicator (text label present)

---

## 6. Dashboard Widgets

### 6.1 Chart Widgets (Chart.js)

**Component:** Analytics charts (line, bar, pie, doughnut)

**Desktop (≥992px):**
```
┌────────────────────────────────────────────────────┐
│ Enrollment Trend (Line Chart)                      │
│        •                                           │
│       ╱ ╲      •                                   │
│      •   ╲    ╱ ╲                                  │
│     ╱     ╲  •   ╲   •                             │
│    •       ╲╱     ╲ ╱                              │
│                   •                                │
│  Jan  Feb  Mar  Apr  May  Jun                      │
└────────────────────────────────────────────────────┘
```

**Tablet/Mobile:**
```
┌──────────────────────┐
│ Enrollment Trend     │
│ (Condensed Chart)    │
│   •                  │
│  ╱ ╲   •             │
│ •   ╲ ╱ ╲            │
│      •   •           │
│ Jan Mar May          │
└──────────────────────┘
```

**Figma Evidence:** ✅ Charts observed in Admin dashboard (1:1413)

**Behavior:**
- Charts are responsive via Chart.js `maintainAspectRatio: true`
- Reduce data points on mobile (e.g., show every other month)
- Stack chart legends below chart on mobile
- Touch-friendly tooltips (larger touch target)

**Chart.js Configuration:**
```javascript
const chartOptions = {
  responsive: true,
  maintainAspectRatio: true,
  aspectRatio: window.innerWidth < 768 ? 1.5 : 2,
  plugins: {
    legend: {
      position: window.innerWidth < 768 ? 'bottom' : 'top',
      labels: {
        padding: window.innerWidth < 768 ? 10 : 15,
        font: {
          size: window.innerWidth < 768 ? 11 : 12
        }
      }
    },
    tooltip: {
      mode: 'index',
      intersect: false,
      padding: window.innerWidth < 768 ? 8 : 12
    }
  },
  scales: {
    x: {
      ticks: {
        maxRotation: window.innerWidth < 768 ? 45 : 0,
        font: {
          size: window.innerWidth < 768 ? 10 : 11
        }
      }
    }
  }
};
```

**Accessibility:**
- Chart has descriptive `<title>` and `aria-label`
- Provide data table alternative (visually hidden, screen reader accessible)
- Color not sole differentiator (use patterns, labels)
- Keyboard navigation for chart tooltips (if supported by Chart.js plugin)

---

## 7. Tables and Data Display

### 7.1 Responsive Table Strategy

**Desktop (≥768px):**
```
┌────────────────────────────────────────────────────┐
│ Name         Email              Status    Actions  │
├────────────────────────────────────────────────────┤
│ John Doe     john@example.com   Active    [Edit]   │
│ Jane Smith   jane@example.com   Inactive  [Edit]   │
└────────────────────────────────────────────────────┘
```

**Mobile (<768px) — Card Layout:**
```
┌──────────────────────────────────┐
│ John Doe                   Active│
│ john@example.com                 │
│ [Edit] [View Details →]          │
├──────────────────────────────────┤
│ Jane Smith               Inactive│
│ jane@example.com                 │
│ [Edit] [View Details →]          │
└──────────────────────────────────┘
```

**Figma Evidence:** ✅ Tables observed in Grades (1:1752), Admin dashboard (1:1413)

**Bootstrap Approach:**

**Option 1: Responsive table with horizontal scroll**
```html
<div class="table-responsive">
  <table class="table table-hover">
    <thead>
      <tr>
        <th>Name</th>
        <th>Email</th>
        <th>Status</th>
        <th>Actions</th>
      </tr>
    </thead>
    <tbody>
      @foreach (var user in Model.Users) {
        <tr>
          <td>@user.Name</td>
          <td>@user.Email</td>
          <td><span class="badge bg-success">@user.Status</span></td>
          <td><a href="/admin/users/@user.Id/edit" class="btn btn-sm btn-outline-primary">Edit</a></td>
        </tr>
      }
    </tbody>
  </table>
</div>
```

**Option 2: Mobile card layout (preferred for complex tables)**
```html
<!-- Desktop table (≥768px) -->
<div class="d-none d-md-block">
  <table class="table">
    <!-- Table structure -->
  </table>
</div>

<!-- Mobile card list (<768px) -->
<div class="d-md-none">
  @foreach (var user in Model.Users) {
    <div class="card mb-3">
      <div class="card-body">
        <div class="d-flex justify-content-between align-items-start mb-2">
          <h6 class="mb-0">@user.Name</h6>
          <span class="badge bg-success">@user.Status</span>
        </div>
        <p class="text-muted small mb-3">@user.Email</p>
        <div class="d-flex gap-2">
          <a href="/admin/users/@user.Id" class="btn btn-sm btn-outline-primary">View</a>
          <a href="/admin/users/@user.Id/edit" class="btn btn-sm btn-primary">Edit</a>
        </div>
      </div>
    </div>
  }
</div>
```

**CSS for Option 2:**
```css
/* Ensure consistent mobile card styling */
@media (max-width: 767px) {
  .mobile-card-list .card {
    border-radius: 8px;
    box-shadow: 0 1px 3px rgba(0, 0, 0, 0.1);
  }
  
  .mobile-card-list .card-body {
    padding: 1rem;
  }
}
```

**Accessibility:**
- Table has `<caption>` or `aria-label` describing content
- Proper `<th>` headers with `scope="col"` or `scope="row"`
- Sortable columns have `aria-sort` attribute
- Mobile cards maintain semantic order (name → email → status → actions)
- Action buttons have descriptive labels (not just icons)

---

### 7.2 Student Grades Table

**Desktop:**
```
┌───────────────────────────────────────────────────────┐
│ Assignment          Due Date    Score    Status       │
├───────────────────────────────────────────────────────┤
│ Quiz 1: Intro       Nov 15      85/100   Graded       │
│ Assignment 1        Nov 20      92/100   Graded       │
│ Midterm Exam        Nov 25      —        Pending      │
└───────────────────────────────────────────────────────┘
```

**Mobile:**
```
┌────────────────────────────────┐
│ Quiz 1: Intro            Graded│
│ Due: Nov 15 · Score: 85/100    │
├────────────────────────────────┤
│ Assignment 1             Graded│
│ Due: Nov 20 · Score: 92/100    │
├────────────────────────────────┤
│ Midterm Exam            Pending│
│ Due: Nov 25 · Score: —         │
└────────────────────────────────┘
```

**Figma Evidence:** ✅ Observed in Grades and submissions (1:1752)

**Implementation:** Use Option 2 (dual layout: table on desktop, cards on mobile) from 7.1

---

## 8. Forms and Input

### 8.1 Form Layout Patterns

**Desktop (≥768px):**
```
┌────────────────────────────────────────┐
│ Label                                  │
│ [Input field (full width)__________]   │
│                                        │
│ ┌──────────────┐ ┌──────────────┐     │
│ │ First Name   │ │ Last Name    │     │ (Two-column)
│ └──────────────┘ └──────────────┘     │
│                                        │
│ [Cancel] [Submit]                      │
└────────────────────────────────────────┘
```

**Mobile (<768px):**
```
┌──────────────────────┐
│ Label                │
│ [Input (Full)_____]  │  (Stacked, single column)
│                      │
│ First Name           │
│ [Input_____________] │
│                      │
│ Last Name            │
│ [Input_____________] │
│                      │
│ [Cancel] [Submit]    │
└──────────────────────┘
```

**Figma Evidence:** ✅ Forms observed in Authentication (6:2), Enrollment (1:3987), Profile settings (1:2858)

**Bootstrap Implementation:**
```html
<form>
  <!-- Full-width input -->
  <div class="mb-3">
    <label for="email" class="form-label">Email address *</label>
    <input type="email" class="form-control" id="email" 
           placeholder="you@example.com" required 
           aria-describedby="emailHelp">
    <div id="emailHelp" class="form-text">We'll never share your email.</div>
    <div class="invalid-feedback">Please enter a valid email address.</div>
  </div>
  
  <!-- Two-column row (desktop) -->
  <div class="row g-3 mb-3">
    <div class="col-12 col-md-6">
      <label for="firstName" class="form-label">First Name *</label>
      <input type="text" class="form-control" id="firstName" required>
      <div class="invalid-feedback">First name is required.</div>
    </div>
    <div class="col-12 col-md-6">
      <label for="lastName" class="form-label">Last Name *</label>
      <input type="text" class="form-control" id="lastName" required>
      <div class="invalid-feedback">Last name is required.</div>
    </div>
  </div>
  
  <!-- Button group -->
  <div class="d-flex gap-2 justify-content-end">
    <a href="/cancel" class="btn btn-outline-secondary">Cancel</a>
    <button type="submit" class="btn btn-primary">Submit</button>
  </div>
</form>
```

**Form Sizing:**
- Input height: Minimum 44px for touch targets (WCAG 2.2 AA)
- Label spacing: 0.5rem (8px) above input
- Input spacing: 1rem (16px) between fields (`mb-3`)
- Button spacing: 0.5rem (8px) gap between buttons

**Accessibility:**
- Every input has associated `<label>` (explicit `for` attribute)
- Required fields marked with asterisk (*) and `required` attribute
- Help text linked with `aria-describedby`
- Validation messages use `.invalid-feedback` (shown on `.is-invalid`)
- Error messages announced by screen readers
- Keyboard navigation: Tab through fields, Enter submits
- Focus visible: 2px outline, primary color, 3:1 contrast

---

### 8.2 Mobile Input Considerations

**Input Types:**
```html
<!-- Email triggers email keyboard -->
<input type="email" class="form-control" inputmode="email">

<!-- Number triggers numeric keypad -->
<input type="number" class="form-control" inputmode="numeric">

<!-- Telephone triggers phone keypad -->
<input type="tel" class="form-control" inputmode="tel">

<!-- URL triggers URL keyboard (with .com button) -->
<input type="url" class="form-control" inputmode="url">

<!-- Search triggers search keyboard (with search button) -->
<input type="search" class="form-control">
```

**Touch Targets:**
- Minimum size: 44×44px (WCAG 2.2 Level AA, Success Criterion 2.5.8)
- Spacing between targets: 8px minimum
- Bootstrap default button height: 38px — increase for mobile:

```css
@media (max-width: 767px) {
  .btn {
    min-height: 44px;
    padding: 0.5rem 1rem;
  }
  
  .form-control, .form-select {
    min-height: 44px;
    font-size: 16px; /* Prevents iOS zoom on focus */
  }
}
```

**iOS Zoom Prevention:**
```css
/* iOS Safari zooms in when input font-size < 16px */
@media (max-width: 767px) {
  input, textarea, select {
    font-size: 16px !important;
  }
}
```

---

## 9. Dialogs and Modals

### 9.1 Modal Dialog Behavior

**Desktop (≥576px):**
```
         ┌────────────────────────┐
         │ Modal Title       [×]  │
         ├────────────────────────┤
         │ Modal content here...  │
         │                        │
         │ [Cancel] [Confirm]     │
         └────────────────────────┘
```

**Figma Evidence:** ⚠️ Dialogs implied in workflows but not explicitly designed in inventory

**Behavior:**
- Centered on screen
- Semi-transparent backdrop (50% black overlay)
- Max width: 500px (default), 800px (large), 1140px (xl)
- Vertically scrollable if content exceeds viewport

**Mobile (<576px):**
```
┌────────────────────────┐
│ Modal Title       [×]  │
├────────────────────────┤
│ Modal content here...  │
│                        │
│                        │
│                        │
│ [Cancel] [Confirm]     │
└────────────────────────┘
```

**Behavior:**
- Full-screen or near-full-screen (small margin)
- Slides up from bottom (optional transition)
- Buttons stack vertically on very small screens

**Bootstrap Implementation:**
```html
<div class="modal fade" id="exampleModal" tabindex="-1" 
     aria-labelledby="exampleModalLabel" aria-hidden="true">
  <div class="modal-dialog modal-dialog-centered">
    <div class="modal-content">
      <div class="modal-header">
        <h5 class="modal-title" id="exampleModalLabel">Modal title</h5>
        <button type="button" class="btn-close" data-bs-dismiss="modal" 
                aria-label="Close"></button>
      </div>
      <div class="modal-body">
        <p>Modal content goes here...</p>
      </div>
      <div class="modal-footer">
        <button type="button" class="btn btn-secondary" 
                data-bs-dismiss="modal">Cancel</button>
        <button type="button" class="btn btn-primary">Confirm</button>
      </div>
    </div>
  </div>
</div>
```

**Responsive Variants:**
```html
<!-- Full-screen on mobile, centered on desktop -->
<div class="modal-dialog modal-dialog-centered modal-fullscreen-sm-down">
  <!-- Full-screen on screens < 576px -->
</div>

<!-- Different sizes -->
<div class="modal-dialog modal-sm">...</div>  <!-- 300px -->
<div class="modal-dialog">...</div>           <!-- 500px default -->
<div class="modal-dialog modal-lg">...</div>  <!-- 800px -->
<div class="modal-dialog modal-xl">...</div>  <!-- 1140px -->
```

**Accessibility:**
- `role="dialog"` and `aria-modal="true"` (implicit on `.modal`)
- `aria-labelledby` references modal title ID
- Focus trap: Tab cycles within modal, cannot escape
- Escape key closes modal
- Backdrop click closes modal (unless `data-bs-backdrop="static"`)
- Focus returns to trigger element on close
- Screen reader announces: "Dialog opened: [Title]"

---

### 9.2 Toast Notifications

**Desktop/Tablet:**
```
                             ┌──────────────────────┐
                             │ ✅ Success!          │
                             │ Your changes saved.  │
                             └──────────────────────┘
```

**Mobile:**
```
┌──────────────────────┐
│ ✅ Success!          │
│ Your changes saved.  │
└──────────────────────┘
```

**Figma Evidence:** ❌ **Proposed pattern** — standard Bootstrap 5 toast notifications

**Position:**
- Desktop: Top-right corner
- Mobile: Top-center or bottom-center (less intrusive)

**Bootstrap Implementation:**
```html
<div class="toast-container position-fixed top-0 end-0 p-3">
  <div class="toast" role="alert" aria-live="polite" aria-atomic="true">
    <div class="toast-header">
      <strong class="me-auto">Success</strong>
      <small class="text-muted">just now</small>
      <button type="button" class="btn-close" data-bs-dismiss="toast" 
              aria-label="Close"></button>
    </div>
    <div class="toast-body">
      Your changes have been saved successfully.
    </div>
  </div>
</div>
```

**Mobile Positioning:**
```html
<!-- Bottom-center on mobile, top-right on desktop -->
<div class="toast-container position-fixed bottom-0 start-50 translate-middle-x p-3 d-md-none">
  <!-- Mobile toasts -->
</div>
<div class="toast-container position-fixed top-0 end-0 p-3 d-none d-md-block">
  <!-- Desktop toasts -->
</div>
```

**Accessibility:**
- `role="alert"` or `role="status"` (depending on urgency)
- `aria-live="polite"` (announces without interrupting)
- `aria-atomic="true"` (announces entire message)
- Auto-dismiss after 5 seconds (or user closes)
- Sufficient color contrast for text and background

---

## 10. Video Learning Interface

### 10.1 Course Video Player

**Desktop (≥992px):**
```
┌─────────────┬──────────────────────────────────────┐
│ Curriculum  │ Video Player (16:9)                  │
│ Sidebar     │ ┌──────────────────────────────────┐ │
│             │ │                                  │ │
│ Lesson 1    │ │  [Video Content]                 │ │
│ Lesson 2 ✓  │ │                                  │ │
│ Lesson 3 ◉  │ └──────────────────────────────────┘ │
│ Lesson 4    │ [Play ▶] [Volume 🔊] [⚙️] [⛶ Full] │
│             │                                      │
│             │ Tabs: [Overview] [Notes] [Q&A]       │
│             │ Tab content area...                  │
└─────────────┴──────────────────────────────────────┘
```

**Figma Evidence:** ✅ Observed in Course player desktop (33:2)

**Behavior:**
- Video maintains 16:9 aspect ratio
- Video.js player with custom controls
- Curriculum sidebar fixed left (280px)
- Tabs below video for supplementary content

**Tablet (768px-991px):**
```
┌──────────────────────────────────────────────┐
│ [≡ Curriculum]  Lesson 3 Title               │
├──────────────────────────────────────────────┤
│ Video Player (16:9, Full Width)              │
│ ┌──────────────────────────────────────────┐ │
│ │                                          │ │
│ │  [Video Content]                         │ │
│ │                                          │ │
│ └──────────────────────────────────────────┘ │
│ [Play ▶] [🔊] [⚙️] [⛶]                       │
├──────────────────────────────────────────────┤
│ Tabs: [Overview] [Notes] [Q&A]               │
│ Tab content...                               │
└──────────────────────────────────────────────┘
```

**Figma Evidence:** ✅ Observed in Course player tablet (33:472)

**Behavior:**
- Curriculum collapses to offcanvas drawer
- Video expands to full width
- Tabs remain below video

**Mobile (<768px):**
```
┌──────────────────────┐
│ [≡] Lesson Title     │
├──────────────────────┤
│ Video (Full Width)   │
│ ┌──────────────────┐ │
│ │                  │ │
│ │  [Video]         │ │
│ │                  │ │
│ └──────────────────┘ │
│ [▶][🔊][⚙️][⛶]      │
├──────────────────────┤
│ Tabs (Swipeable)     │
│ ┌──────────────────┐ │
│ │ Tab Content      │ │
│ └──────────────────┘ │
└──────────────────────┘
```

**Figma Evidence:** ✅ Observed in Course player mobile (33:907)

**Behavior:**
- Curriculum in offcanvas drawer
- Video expands to full width (portrait orientation)
- Rotate device prompt for landscape viewing
- Fullscreen mode recommended for better viewing

**Video.js Configuration:**
```javascript
const player = videojs('video-player', {
  responsive: true,
  fluid: true, // Maintains aspect ratio, fills container
  aspectRatio: '16:9',
  controls: true,
  preload: 'metadata',
  playbackRates: [0.5, 0.75, 1, 1.25, 1.5, 2],
  controlBar: {
    children: [
      'playToggle',
      'volumePanel',
      'currentTimeDisplay',
      'timeDivider',
      'durationDisplay',
      'progressControl',
      'remainingTimeDisplay',
      'playbackRateMenuButton',
      'qualitySelector',
      'fullscreenToggle'
    ]
  }
});

// Mobile-specific adjustments
if (window.innerWidth < 768) {
  player.controlBar.progressControl.disable(); // Simplify on small screens
  player.bigPlayButton.show(); // Large play button for touch
}
```

**Responsive Video Container:**
```html
<div class="video-container">
  <video id="video-player" class="video-js vjs-big-play-centered" 
         poster="@Model.Lesson.ThumbnailUrl">
    <source src="@Model.Lesson.VideoUrl" type="video/mp4">
    <p class="vjs-no-js">
      To view this video please enable JavaScript, and consider upgrading to a 
      web browser that <a href="https://videojs.com/html5-video-support/" target="_blank">
      supports HTML5 video</a>
    </p>
  </video>
</div>
```

```css
.video-container {
  width: 100%;
  max-width: 100%;
  position: relative;
  background: #000;
}

.video-js {
  width: 100%;
  height: auto;
}

/* Ensure 16:9 aspect ratio */
.video-js.vjs-fluid {
  padding-top: 56.25%; /* 16:9 ratio */
}

/* Mobile fullscreen adjustments */
@media (max-width: 767px) {
  .video-js .vjs-control-bar {
    font-size: 14px; /* Slightly larger controls */
  }
  
  .video-js .vjs-big-play-button {
    font-size: 3em; /* Larger play button */
  }
}
```

**Accessibility:**
- Video has captions/subtitles (CC) for WCAG 2.2 Level AA
- Keyboard controls: Space (play/pause), Arrow keys (seek), M (mute), F (fullscreen)
- Focus visible on all controls
- Screen reader announces player state changes
- Transcript provided in Overview tab (optional but recommended)

---

### 10.2 Video Player Tabs (Notes, Q&A, Resources)

**Desktop:**
```
Tabs: [Overview] [Notes] [Q&A] [Resources]
┌────────────────────────────────────────────┐
│ Tab Content Area (Full Width Below Video)  │
│                                            │
│ Notes:                                     │
│ • Note 1 at timestamp 05:32                │
│ • Note 2 at timestamp 12:15                │
│                                            │
│ [Add New Note]                             │
└────────────────────────────────────────────┘
```

**Mobile:**
```
Tabs: [Overview ▾]  (Dropdown)
┌──────────────────┐
│ Tab Content      │
│ (Stacked)        │
│                  │
│ Note 1 (05:32)   │
│ Note 2 (12:15)   │
│                  │
│ [+ Add Note]     │
└──────────────────┘
```

**Behavior:**
- Desktop: Horizontal tabs (Bootstrap `.nav-tabs`)
- Mobile: Dropdown menu or swipeable tabs
- Content area scrollable independently of video

**Bootstrap Implementation:**
```html
<!-- Desktop Tabs (≥768px) -->
<ul class="nav nav-tabs d-none d-md-flex" role="tablist">
  <li class="nav-item" role="presentation">
    <button class="nav-link active" data-bs-toggle="tab" 
            data-bs-target="#overview" role="tab">Overview</button>
  </li>
  <li class="nav-item" role="presentation">
    <button class="nav-link" data-bs-toggle="tab" 
            data-bs-target="#notes" role="tab">Notes</button>
  </li>
  <li class="nav-item" role="presentation">
    <button class="nav-link" data-bs-toggle="tab" 
            data-bs-target="#qa" role="tab">Q&A</button>
  </li>
</ul>

<!-- Mobile Dropdown (<768px) -->
<div class="dropdown d-md-none mb-3">
  <button class="btn btn-outline-secondary dropdown-toggle w-100" 
          type="button" data-bs-toggle="dropdown">
    Overview
  </button>
  <ul class="dropdown-menu w-100">
    <li><a class="dropdown-item" href="#overview" data-tab="overview">Overview</a></li>
    <li><a class="dropdown-item" href="#notes" data-tab="notes">Notes</a></li>
    <li><a class="dropdown-item" href="#qa" data-tab="qa">Q&A</a></li>
  </ul>
</div>

<div class="tab-content">
  <div class="tab-pane fade show active" id="overview" role="tabpanel">
    <p>Lesson overview content...</p>
  </div>
  <div class="tab-pane fade" id="notes" role="tabpanel">
    <!-- Notes list -->
  </div>
  <div class="tab-pane fade" id="qa" role="tabpanel">
    <!-- Q&A content -->
  </div>
</div>
```

**Accessibility:**
- Tabs use proper ARIA roles: `role="tablist"`, `role="tab"`, `role="tabpanel"`
- Selected tab has `aria-selected="true"`
- Tab panels have `aria-labelledby` referencing tab ID
- Keyboard navigation: Arrow keys switch tabs, Tab moves to panel content

---

## 11. Accessibility Requirements

### 11.1 WCAG 2.2 Level AA Compliance

**Reference:** [WCAG 2.2 Guidelines](https://www.w3.org/WAI/WCAG22/quickref/)

**Perceivable:**

1. **Text Alternatives (1.1.1)**
   - All images have descriptive `alt` text
   - Decorative images use `alt=""` or `aria-hidden="true"`
   - Form inputs have associated labels

2. **Captions and Audio Descriptions (1.2.1-1.2.5)**
   - Video content includes captions/subtitles (CC)
   - Audio descriptions provided for video-only content (if applicable)
   - Transcripts available for audio and video

3. **Adaptable Content (1.3.1-1.3.3)**
   - Semantic HTML (`<nav>`, `<main>`, `<article>`, `<aside>`, `<header>`, `<footer>`)
   - Proper heading hierarchy (H1 → H2 → H3)
   - Reading order matches visual order
   - Instructions do not rely on shape, size, visual location alone

4. **Distinguishable (1.4.1-1.4.13)**
   - **Color Contrast:** Minimum 4.5:1 for normal text, 3:1 for large text (18px+ or 14px+ bold)
   - Color not sole indicator of information (use icons, labels, patterns)
   - Text resizable up to 200% without loss of functionality
   - No background images behind text (or sufficient contrast)
   - Focus visible: 3:1 contrast ratio for focus indicators

**Operable:**

5. **Keyboard Accessible (2.1.1-2.1.4)**
   - All interactive elements operable via keyboard
   - Tab order logical and predictable
   - Focus trapped in modals/dialogs until closed
   - No keyboard traps (can always navigate away)

6. **Enough Time (2.2.1-2.2.2)**
   - No time limits on reading or interaction (or adjustable)
   - Auto-advancing carousels have pause/stop controls

7. **Seizures and Physical Reactions (2.3.1)**
   - No content flashes more than 3 times per second

8. **Navigable (2.4.1-2.4.7)**
   - Skip navigation link ("Skip to main content")
   - Page titles descriptive (`<title>`)
   - Focus order preserves meaning and operability
   - Link purpose clear from link text or context
   - Multiple navigation mechanisms (menu, search, sitemap)
   - Headings and labels descriptive
   - Focus visible (2px outline, primary color, 3:1 contrast)

9. **Input Modalities (2.5.1-2.5.8)**
   - **Touch targets:** Minimum 44×44px (Level AA for 2.5.8)
   - Pointer gestures have single-pointer alternative
   - Touch/click cancellation available (up event, not down)
   - Labels match accessible names

**Understandable:**

10. **Readable (3.1.1-3.1.2)**
    - Page language declared (`<html lang="en">`)
    - Language changes marked (`<span lang="ar">`)

11. **Predictable (3.2.1-3.2.4)**
    - Focus does not trigger unexpected context changes
    - Input does not trigger unexpected context changes
    - Navigation consistent across pages
    - Components identified consistently

12. **Input Assistance (3.3.1-3.3.4)**
    - Error messages identify errors clearly
    - Labels and instructions provided for user input
    - Error suggestions provided (if known)
    - Reversible, checked, or confirmed for legal/financial/data submissions

**Robust:**

13. **Compatible (4.1.1-4.1.3)**
    - Valid HTML (no duplicate IDs, proper nesting)
    - `name`, `role`, `value` available for assistive technologies
    - Status messages announced without receiving focus (`role="status"`, `role="alert"`, `aria-live`)

---

### 11.2 Responsive Accessibility Considerations

**Touch Targets (Mobile):**
- Minimum size: 44×44px (WCAG 2.2 Level AA, Success Criterion 2.5.8)
- Spacing between targets: 8px minimum
- Increase default Bootstrap button/input size on mobile:

```css
@media (max-width: 767px) {
  .btn, .form-control, .form-select {
    min-height: 44px;
    padding: 0.5rem 1rem;
  }
}
```

**Focus Indicators:**
- Always visible (never `outline: none` without replacement)
- 2px solid outline, primary color
- 3:1 contrast ratio with background
- Consistent across all interactive elements

```css
:focus-visible {
  outline: 2px solid var(--bs-primary);
  outline-offset: 2px;
}

/* Remove default outline, replace with custom */
button:focus:not(:focus-visible), 
a:focus:not(:focus-visible) {
  outline: none;
}
```

**Screen Reader Announcements:**
- Offcanvas/modal opened: "Dialog opened: [Title]"
- Form validation: Error messages announced immediately
- Dynamic content changes: Use `aria-live` regions
- Loading states: "Loading, please wait"

**Keyboard Navigation:**
- Tab order logical (left-to-right, top-to-bottom)
- Skip navigation link (jump to main content)
- Modal/offcanvas: Focus trap, Escape closes
- Dropdown menus: Arrow keys navigate
- Tables: Arrow keys navigate cells (optional enhancement)

**Responsive Images:**
- Always provide `alt` text
- Use `loading="lazy"` for below-fold images
- Responsive images with `srcset` for different resolutions

```html
<img src="thumbnail-800.jpg" 
     srcset="thumbnail-400.jpg 400w, 
             thumbnail-800.jpg 800w, 
             thumbnail-1200.jpg 1200w"
     sizes="(max-width: 600px) 400px, 
            (max-width: 1200px) 800px, 
            1200px"
     alt="Introduction to Web Development course thumbnail" 
     loading="lazy">
```

---

### 11.3 Testing Tools and Checklist

**Automated Testing:**
- **axe DevTools** (browser extension) — identifies WCAG violations
- **WAVE** (WebAIM) — visual accessibility evaluation
- **Lighthouse** (Chrome DevTools) — accessibility score and audit
- **Pa11y** (CLI tool) — automated accessibility testing in CI/CD

**Manual Testing:**
- **Keyboard navigation:** Tab through all interactive elements, use Enter/Space to activate
- **Screen reader testing:** NVDA (Windows), JAWS (Windows), VoiceOver (macOS/iOS), TalkBack (Android)
- **Zoom testing:** Increase browser zoom to 200%, ensure layout does not break
- **Touch target testing:** Use mobile device or DevTools device emulation, verify 44×44px minimum
- **Color contrast testing:** Use Colour Contrast Analyser (CCA) tool
- **Responsive testing:** Test all breakpoints (390px, 768px, 834px, 1440px)

**Checklist (Per Page):**
- [ ] All images have alt text
- [ ] Forms have labels and validation messages
- [ ] Color contrast ≥ 4.5:1 for text
- [ ] Touch targets ≥ 44×44px on mobile
- [ ] Keyboard navigation works (no traps)
- [ ] Focus indicators visible
- [ ] Semantic HTML landmarks used
- [ ] Heading hierarchy correct (H1 → H2 → H3)
- [ ] ARIA attributes correct (if used)
- [ ] Screen reader announcements tested
- [ ] Responsive layouts do not break
- [ ] Video captions/subtitles present

---

## 12. Implementation Checklist

### 12.1 Global Responsive Setup

**Bootstrap 5 Configuration:**
```html
<!-- Add to _Layout.cshtml <head> -->
<meta name="viewport" content="width=device-width, initial-scale=1">
<link href="https://cdn.jsdelivr.net/npm/bootstrap@5.3.2/dist/css/bootstrap.min.css" 
      rel="stylesheet">
<link href="~/css/eduhub-custom.css" rel="stylesheet">

<!-- Before </body> -->
<script src="https://cdn.jsdelivr.net/npm/bootstrap@5.3.2/dist/js/bootstrap.bundle.min.js"></script>
<script src="~/js/eduhub-responsive.js"></script>
```

**Custom CSS Variables:**
```css
/* eduhub-custom.css */
:root {
  --bs-primary: #5B50E8;
  --bs-body-font-family: 'Inter', sans-serif;
  --bs-border-radius: 8px;
  --bs-btn-padding-x: 18px;
  --bs-btn-font-size: 13px;
  --bs-btn-font-weight: 600;
}

/* Touch target enforcement */
@media (max-width: 767px) {
  .btn, .form-control, .form-select, .nav-link {
    min-height: 44px;
  }
  
  .form-control, .form-select {
    font-size: 16px; /* Prevent iOS zoom */
  }
}
```

---

### 12.2 Per-Component Checklist

**For Each Component:**
1. [ ] Desktop layout implemented (≥992px)
2. [ ] Tablet layout tested (768px-991px)
3. [ ] Mobile layout tested (<768px)
4. [ ] Touch targets ≥ 44×44px on mobile
5. [ ] Focus indicators visible and styled
6. [ ] Keyboard navigation tested
7. [ ] Screen reader tested
8. [ ] Color contrast validated (4.5:1 minimum)
9. [ ] Responsive images use `srcset` or `loading="lazy"`
10. [ ] Offcanvas/modal tested on mobile

**Navigation Components:**
- [ ] Public header collapses to offcanvas on mobile
- [ ] Workspace sidebar collapses to offcanvas on tablet/mobile
- [ ] Hamburger menu icon visible and functional
- [ ] Skip navigation link present

**Tables:**
- [ ] Horizontal scroll on mobile (`.table-responsive`)
- [ ] OR card layout alternative for mobile

**Forms:**
- [ ] Two-column inputs stack on mobile
- [ ] Input types trigger correct mobile keyboards
- [ ] Buttons stack vertically on very small screens

**Video Player:**
- [ ] Maintains 16:9 aspect ratio
- [ ] Curriculum sidebar collapses on tablet/mobile
- [ ] Controls touch-friendly on mobile
- [ ] Fullscreen mode tested

---

### 12.3 Browser and Device Testing Matrix

| Device Category | Browsers | Viewports | Priority |
|-----------------|----------|-----------|----------|
| **Desktop** | Chrome, Firefox, Edge, Safari | 1440px, 1920px | High |
| **Tablet** | Chrome, Safari (iPad) | 768px, 834px, 1024px (landscape) | High |
| **Mobile** | Chrome, Safari (iPhone), Samsung Internet | 390px, 414px, 375px | High |
| **Large Desktop** | Chrome, Firefox | 2560px, 3440px | Low |

**Testing Devices:**
- **Desktop:** Windows 11, macOS Sonoma
- **Tablet:** iPad (10th gen), iPad Pro, Android tablet
- **Mobile:** iPhone 14/15, Samsung Galaxy S23, Pixel 7

**DevTools Emulation:**
- Chrome DevTools → Device Toolbar (Cmd+Shift+M / Ctrl+Shift+M)
- Preset devices: iPhone SE, iPhone 14, iPad, iPad Pro, Samsung Galaxy S20

---

## Appendix A: Bootstrap 5 Responsive Utilities Reference

### Display Utilities
```html
<!-- Hide on mobile, show on desktop -->
<div class="d-none d-md-block">Desktop only</div>

<!-- Show on mobile, hide on desktop -->
<div class="d-block d-md-none">Mobile only</div>

<!-- Show on tablet and up -->
<div class="d-none d-md-block">Tablet and desktop</div>
```

### Flexbox Utilities
```html
<!-- Stack on mobile, row on desktop -->
<div class="d-flex flex-column flex-md-row">
  <div>Item 1</div>
  <div>Item 2</div>
</div>

<!-- Center on mobile, left-align on desktop -->
<div class="d-flex justify-content-center justify-content-md-start">
  Content
</div>
```

### Spacing Utilities
```html
<!-- Larger padding on desktop -->
<div class="p-3 p-md-4 p-lg-5">Content</div>

<!-- Margin bottom on mobile, margin end on desktop -->
<div class="mb-3 mb-md-0 me-md-3">Content</div>
```

### Typography Utilities
```html
<!-- Smaller text on mobile -->
<p class="fs-6 fs-md-5 fs-lg-4">Responsive text size</p>

<!-- Center on mobile, left on desktop -->
<h1 class="text-center text-md-start">Heading</h1>
```

---

## Appendix B: Custom Responsive Mixins (Sass)

If using Sass for custom styles:

```scss
// eduhub-mixins.scss
@import '~bootstrap/scss/functions';
@import '~bootstrap/scss/variables';
@import '~bootstrap/scss/mixins';

// Mobile-first media queries
@mixin mobile-only {
  @media (max-width: 767px) { @content; }
}

@mixin tablet-up {
  @media (min-width: 768px) { @content; }
}

@mixin desktop-up {
  @media (min-width: 992px) { @content; }
}

@mixin large-desktop-up {
  @media (min-width: 1200px) { @content; }
}

// Usage example
.custom-component {
  padding: 1rem;
  
  @include tablet-up {
    padding: 1.5rem;
  }
  
  @include desktop-up {
    padding: 2rem;
  }
}
```

---

## Change Log

| Date | Change | Author |
|------|--------|--------|
| 2026-11-27 | Initial responsive guidelines document | Claude Code |

---

## Next Steps

1. **Implement responsive navigation** — Public header and workspace sidebar with offcanvas
2. **Apply grid layouts** — Course directory, dashboard widgets with responsive column counts
3. **Adapt tables** — Implement dual layout (table on desktop, cards on mobile)
4. **Test video player** — Verify Video.js responsive behavior across devices
5. **Validate accessibility** — Run axe DevTools, test keyboard navigation, screen readers
6. **Device testing** — Test on actual devices (iPhone, iPad, Android) and browsers
7. **Document edge cases** — Note any device-specific bugs or workarounds in this document
