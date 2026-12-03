# Component Library

## Overview

This document catalogs reusable UI components identified in the EduHub Figma design system. Components are documented with their design properties, variants, states, and recommended implementation approach using Bootstrap 5 and ASP.NET Core Razor.

**Last Updated:** 2026-11-27  
**Figma Source:** rIcoWLJU7zcDSsrV9ME6Jf  
**Screen Inventory:** 59 unique screens analyzed across 378 Figma frames

---

## Component Classification

- **Observed** — Components identified in Figma designs with documented properties
- **Proposed** — Components inferred from patterns or required by functionality but not fully designed

---

## Table of Contents

1. [Navigation Components](#navigation-components)
2. [Sidebar Components](#sidebar-components)
3. [Button Components](#button-components)
4. [Card Components](#card-components)
5. [Form Components](#form-components)
6. [Table Components](#table-components)
7. [Badge & Tag Components](#badge--tag-components)
8. [Authentication Components](#authentication-components)
9. [Progress Indicators](#progress-indicators)
10. [Dialog & Modal Components](#dialog--modal-components)
11. [Pagination & Filter Components](#pagination--filter-components)
12. [Layout Components](#layout-components)

---

## Navigation Components

### 1. Primary Navigation Bar (Observed)

**Purpose:** Top-level horizontal navigation for authenticated workspace areas.

**Evidence:** Observed in 12+ screens including Student workspace (1:306), Admin dashboard (1:1413), Assignment portal (1:1140), Course player (33:2).

**Design Properties:**
- Width: 200px fixed vertical sidebar
- Position: Left-aligned, full viewport height
- Background: Likely neutral/dark (to be confirmed)
- Includes logo placement and navigation links

**Variants:**
- Student variant (observed in SW screens)
- Admin variant (observed in AW-01)
- Instructor variant (not designed, proposed)

**States:**
- Active/selected link
- Hover state
- Collapsed/expanded (proposed for mobile)

**Design Tokens:**
- Background: TBD
- Link color: TBD
- Active link color: Primary `#5B50E8`
- Font: Inter, TBD weight/size

**Bootstrap 5 Implementation:**
```html
<!-- Use Bootstrap's navbar with custom vertical layout -->
<nav class="navbar navbar-expand-lg navbar-vertical">
  <!-- Custom vertical nav structure -->
</nav>
```

**Razor Implementation:**
- **ViewComponent:** `PrimaryNavigationViewComponent`
- **Location:** `EduHub.Web/ViewComponents/PrimaryNavigation/`
- **Model:** `PrimaryNavigationViewModel` with current user role, active route
- **Partial:** `_PrimaryNavigation.cshtml`

**Accessibility:**
- ARIA landmark `role="navigation"`
- `aria-current="page"` for active link
- Keyboard navigation with Tab/Arrow keys
- Skip navigation link for screen readers
- Sufficient color contrast (minimum 4.5:1 for text)

---

### 2. Public Website Header (Observed)

**Purpose:** Top navigation for unauthenticated public pages (Landing, About, Pricing).

**Evidence:** Observed in Landing page (1:6387), About & contact (1:7116), Pricing (1:2470).

**Design Properties:**
- Full-width horizontal header
- Contains logo, main navigation links, CTA buttons (Sign In, Sign Up)
- Sticky/fixed positioning (to be confirmed)
- Responsive collapse on mobile

**Variants:**
- Desktop (full navigation visible)
- Tablet (may condense)
- Mobile (hamburger menu)

**States:**
- Default
- Scrolled (may add shadow/background)
- Mobile menu open/closed

**Design Tokens:**
- Background: Likely white `#FFFFFF` or transparent
- Text color: TBD
- CTA button: Primary `#5B50E8`
- Height: TBD

**Bootstrap 5 Implementation:**
```html
<nav class="navbar navbar-expand-lg navbar-light bg-white sticky-top">
  <div class="container">
    <a class="navbar-brand" href="/">EduHub</a>
    <button class="navbar-toggler" ... ></button>
    <div class="collapse navbar-collapse">
      <!-- Nav links and CTAs -->
    </div>
  </div>
</nav>
```

**Razor Implementation:**
- **Partial:** `_PublicHeader.cshtml` in Shared layout
- **Layout:** Used in `_PublicLayout.cshtml`
- **Model:** Optional `PublicHeaderViewModel` for active state

**Accessibility:**
- Semantic `<nav>` element
- Mobile toggle with `aria-expanded`, `aria-controls`
- Focus visible styles
- Landmarks for screen reader navigation

---

### 3. Page Heading Component (Observed)

**Purpose:** Consistent page title section with optional breadcrumbs and actions.

**Evidence:** Observed in 24+ screens. Examples: Dashboard heading (1:395), Grades heading (1:1836), Certificates heading (1:4225), Settings heading (2:887).

**Design Properties:**
- Typical dimensions: ~1128-1184px width, 58-85px height
- Contains page title (H1), optional subtitle/description
- May include action buttons or breadcrumbs
- Consistent vertical spacing

**Variants:**
- Simple (title only)
- With subtitle
- With action buttons (e.g., "New Course", "Export")
- With breadcrumbs

**Design Tokens:**
- Title font: Inter, TBD size (likely 24-32px), weight 600-700
- Subtitle font: Inter, smaller size, lighter weight
- Vertical padding: TBD (likely 16-24px)

**Bootstrap 5 Implementation:**
```html
<div class="page-heading mb-4">
  <div class="d-flex justify-content-between align-items-center">
    <div>
      <h1 class="mb-1">@Model.Title</h1>
      @if (!string.IsNullOrEmpty(Model.Subtitle)) {
        <p class="text-muted mb-0">@Model.Subtitle</p>
      }
    </div>
    @if (Model.Actions.Any()) {
      <div>@Html.Partial("_PageActions", Model.Actions)</div>
    }
  </div>
</div>
```

**Razor Implementation:**
- **Partial:** `_PageHeading.cshtml`
- **Model:** `PageHeadingViewModel` with Title, Subtitle, Actions
- **Usage:** Include at top of main content in views

**Accessibility:**
- Single `<h1>` per page
- Logical heading hierarchy (H1 → H2 → H3)
- Action buttons with descriptive labels
- Color not sole indicator of information

---

## Sidebar Components

### 4. Workspace Sidebar (Observed)

**Purpose:** Left navigation sidebar for authenticated workspaces (Student, Admin, Instructor).

**Evidence:** 47+ instances across workspace screens. Labeled as "Sidebar" (240px width) in Student dashboard (1:3), Admin dashboard (1:307).

**Design Properties:**
- Width: 240px fixed
- Height: Full viewport
- Contains navigation sections with icons and labels
- Collapsible sections (inferred)

**Variants:**
- Student sidebar (5 navigation items observed)
- Admin sidebar (different navigation structure)
- Instructor sidebar (not designed, proposed)

**States:**
- Expanded (default desktop)
- Collapsed (icons only, proposed)
- Mobile drawer (overlay, proposed)

**Design Tokens:**
- Background: TBD (likely neutral gray or white)
- Text color: TBD
- Active item background: TBD
- Icon size: TBD
- Item padding: TBD

**Bootstrap 5 Implementation:**
```html
<aside class="sidebar sidebar-workspace">
  <nav class="sidebar-nav">
    <ul class="nav flex-column">
      <li class="nav-item">
        <a class="nav-link active" href="/dashboard">
          <i class="icon"></i>
          <span>Dashboard</span>
        </a>
      </li>
      <!-- More items -->
    </ul>
  </nav>
</aside>
```

**Razor Implementation:**
- **ViewComponent:** `WorkspaceSidebarViewComponent`
- **Location:** `EduHub.Web/ViewComponents/WorkspaceSidebar/`
- **Model:** `WorkspaceSidebarViewModel` with role-based menu items
- **Partial:** `_WorkspaceSidebar.cshtml`

**Accessibility:**
- ARIA `role="complementary"` or `role="navigation"`
- `aria-label="Workspace navigation"`
- Current page indicator with `aria-current="page"`
- Keyboard accessible (Tab through items)
- Focus management when opening/closing on mobile

---

### 5. Course Curriculum Sidebar (Observed)

**Purpose:** Displays course sections, lessons, and progress within the course player.

**Evidence:** Observed in Course player screens (33:191, 33:716, 33:1151). Width: 348-358px depending on viewport.

**Design Properties:**
- Width: 348px (desktop), adaptive on tablet/mobile
- Contains collapsible sections
- Shows lesson titles, durations, completion status
- Scroll independently from main content

**Variants:**
- Desktop (fixed right sidebar)
- Tablet (may stack below video)
- Mobile (accordion below video)

**States:**
- Section expanded/collapsed
- Lesson active (currently playing)
- Lesson completed (checkmark)
- Lesson locked (requires prerequisite)

**Design Tokens:**
- Background: TBD (likely light gray or white)
- Section header background: TBD
- Active lesson: Primary `#5B50E8` or background tint
- Completed icon color: Success green (TBD)
- Border/divider: TBD

**Bootstrap 5 Implementation:**
```html
<aside class="course-curriculum">
  <div class="accordion" id="courseSections">
    @foreach (var section in Model.Sections) {
      <div class="accordion-item">
        <h2 class="accordion-header">
          <button class="accordion-button" ...>@section.Title</button>
        </h2>
        <div class="accordion-collapse collapse show">
          <div class="accordion-body">
            <ul class="lesson-list">
              @foreach (var lesson in section.Lessons) {
                <li class="lesson-item @(lesson.IsActive ? "active" : "")">
                  <!-- Lesson content -->
                </li>
              }
            </ul>
          </div>
        </div>
      </div>
    }
  </div>
</aside>
```

**Razor Implementation:**
- **ViewComponent:** `CourseCurriculumViewComponent`
- **Location:** `EduHub.Web/ViewComponents/CourseCurriculum/`
- **Model:** `CourseCurriculumViewModel` with sections, lessons, progress
- **Partial:** `_CourseCurriculum.cshtml`

**Accessibility:**
- Semantic HTML5 aside
- Accordion with proper ARIA (`aria-expanded`, `aria-controls`)
- Completion status announced to screen readers
- Keyboard navigable list
- Focus visible on active lesson

---

## Button Components

### 6. Primary Button (Observed)

**Purpose:** Main call-to-action button for primary actions.

**Evidence:** Node 1:6407. Used throughout authentication, enrollment, forms.

**Design Properties:**
- Background: `#5B50E8` (primary purple)
- Text color: `#FFFFFF` (white)
- Font: Inter, 13px, weight 600 (Semi Bold)
- Border radius: 8px
- Horizontal padding: 18px
- Vertical padding: TBD (likely 10-12px)
- Text alignment: Centered

**Variants:**
- Default (primary action)
- Secondary button (proposed: outlined or gray background)
- Tertiary/text button (proposed: text only, no background)
- Danger button (proposed: red for destructive actions)
- Success button (proposed: green for confirmations)

**States:**
- Default
- Hover (darker shade proposed)
- Active/pressed (even darker)
- Disabled (reduced opacity, no interaction)
- Loading (spinner, disabled state)

**Design Tokens:**
- Background: `#5B50E8` → `--btn-primary-bg`
- Text: `#FFFFFF` → `--btn-primary-text`
- Font family: Inter → `--btn-font-family`
- Font size: 13px → `--btn-font-size`
- Font weight: 600 → `--btn-font-weight`
- Border radius: 8px → `--btn-border-radius`
- Padding X: 18px → `--btn-padding-x`
- Hover background: TBD → `--btn-primary-bg-hover`

**Bootstrap 5 Implementation:**
```html
<!-- Override Bootstrap button styles -->
<button type="submit" class="btn btn-primary">
  Sign In
</button>

<!-- With loading state -->
<button type="submit" class="btn btn-primary" disabled>
  <span class="spinner-border spinner-border-sm me-2"></span>
  Processing...
</button>
```

**CSS Customization:**
```css
:root {
  --bs-btn-font-size: 13px;
  --bs-btn-font-weight: 600;
  --bs-btn-border-radius: 8px;
  --bs-btn-padding-x: 18px;
}

.btn-primary {
  background-color: #5B50E8;
  border-color: #5B50E8;
  font-family: Inter, sans-serif;
}

.btn-primary:hover {
  background-color: #4A3FD6; /* Proposed darker shade */
  border-color: #4A3FD6;
}
```

**Razor Implementation:**
- **Tag Helper:** Use built-in `<button>` with Bootstrap classes
- **Helper Method (optional):** `Html.PrimaryButton("Text", "action")`
- **ViewComponent (for complex buttons):** `ButtonViewComponent` with icon, loading state

**Accessibility:**
- Minimum 44×44px touch target (WCAG 2.1 Level AAA)
- Contrast ratio 4.5:1 minimum (white on purple should pass)
- Descriptive button text (avoid "Click here", "Submit")
- Disabled state communicated to screen readers (`aria-disabled`)
- Loading state announced with `aria-live="polite"`
- Focus visible indicator (outline or ring)

---

### 7. Social Authentication Buttons (Observed)

**Purpose:** Third-party OAuth login buttons (Google, Facebook, etc.).

**Evidence:** Observed in Sign In/Create Account screens. Example: "Social authentication" frames (6:149, 6:318, 6:487) with 2 buttons each, 89px height total.

**Design Properties:**
- Outlined style (white background, border)
- Brand icon on left
- "Continue with [Provider]" text
- Full width in mobile, side-by-side on desktop (proposed)
- Likely 44px height each with gap

**Variants:**
- Google
- Facebook
- (Apple, Microsoft, GitHub proposed if needed)

**States:**
- Default
- Hover (subtle background color)
- Active/pressed
- Loading

**Design Tokens:**
- Background: `#FFFFFF`
- Border: TBD (likely light gray)
- Text color: TBD (likely dark gray or black)
- Icon size: TBD (likely 20-24px)
- Border radius: 8px (matches primary button)
- Padding: TBD

**Bootstrap 5 Implementation:**
```html
<div class="social-auth-buttons">
  <button type="button" class="btn btn-outline-secondary btn-social w-100 mb-2">
    <img src="/images/google-icon.svg" alt="" class="me-2" />
    Continue with Google
  </button>
  <button type="button" class="btn btn-outline-secondary btn-social w-100">
    <img src="/images/facebook-icon.svg" alt="" class="me-2" />
    Continue with Facebook
  </button>
</div>
```

**Razor Implementation:**
- **Partial:** `_SocialAuthButtons.cshtml`
- **Model:** `SocialAuthViewModel` with enabled providers
- **Tag Helper (optional):** `<social-auth-button provider="Google" />`

**Accessibility:**
- Descriptive button text ("Continue with Google", not just "Google")
- Brand icon as decorative (`alt=""`) since text describes it
- Keyboard accessible
- Focus visible
- Loading state communicated

---

## Card Components

### 8. Course Card (Observed)

**Purpose:** Display course summary in grid/list views (Course directory, Featured courses).

**Evidence:** Observed in Landing page featured courses (1:5933, 1:5203, 1:6641), Course directory (1:2).

**Design Properties:**
- Contains course thumbnail image
- Course title, instructor name
- Rating (stars) and review count
- Price or enrollment status
- Progress bar (for enrolled courses)
- Hover effect (shadow/lift proposed)

**Variants:**
- Public (unenrolled: shows price)
- Enrolled (shows progress bar)
- Grid layout (3-4 columns)
- List layout (single column, horizontal)

**States:**
- Default
- Hover (shadow, slight scale)
- Active/selected (in multi-select scenarios)
- Loading (skeleton)

**Design Tokens:**
- Background: `#FFFFFF`
- Border: TBD (likely light gray, 1px)
- Border radius: 8px (matches button)
- Padding: TBD
- Shadow: TBD
- Image aspect ratio: TBD (likely 16:9)
- Title font size: TBD
- Price color: TBD (likely dark for emphasis)

**Bootstrap 5 Implementation:**
```html
<div class="card course-card">
  <img src="@Model.ThumbnailUrl" class="card-img-top" alt="@Model.Title" />
  <div class="card-body">
    <h5 class="card-title">@Model.Title</h5>
    <p class="card-text text-muted">@Model.InstructorName</p>
    <div class="d-flex align-items-center mb-2">
      <div class="rating">
        @await Html.PartialAsync("_StarRating", Model.Rating)
      </div>
      <span class="ms-2 text-muted small">(@Model.ReviewCount)</span>
    </div>
    @if (Model.IsEnrolled) {
      <div class="progress mb-2" style="height: 6px;">
        <div class="progress-bar" style="width: @Model.ProgressPercent%"></div>
      </div>
      <span class="small text-muted">@Model.ProgressPercent% complete</span>
    } else {
      <div class="d-flex justify-content-between align-items-center">
        <span class="price fw-bold">@Model.Price</span>
      </div>
    }
  </div>
</div>
```

**Razor Implementation:**
- **Partial:** `_CourseCard.cshtml`
- **Model:** `CourseCardViewModel` with course details
- **ViewComponent:** `CourseCardViewComponent` for reusable logic
- **Location:** `EduHub.Web/Views/Shared/Components/CourseCard/`

**Accessibility:**
- Image with descriptive alt text (course title)
- Semantic heading for card title (H3 or H4 depending on page hierarchy)
- Rating accessible (text alternative for star graphics)
- Link/button to course wraps card or is explicit
- Color contrast for text and rating
- Touch target size for interactive elements

---

### 9. Certificate Preview Card (Observed)

**Purpose:** Display certificate preview with download/share actions.

**Evidence:** Observed in Certificate archive (1:4719), Course completion (1:4719), Public verification (1:4815).

**Design Properties:**
- Dimensions: 1184×653px (desktop), certificate aspect ratio maintained
- Contains certificate preview image/iframe
- Heading section (1184×49-60px)
- Preview caption below image
- Action buttons (Download PDF, Share, Verify)
- Border and shadow for elevation

**Variants:**
- In student archive (list view)
- On completion page (hero placement)
- Public verification page (read-only, no download)

**States:**
- Default
- Loading (generating certificate)
- Error (generation failed)

**Design Tokens:**
- Background: `#FFFFFF`
- Border: TBD
- Border radius: 8px
- Shadow: TBD (medium elevation)
- Preview heading height: 49-60px
- Caption font size: TBD (small)

**Bootstrap 5 Implementation:**
```html
<div class="card certificate-preview-card">
  <div class="card-header">
    <h3 class="mb-0">Certificate of Completion</h3>
  </div>
  <div class="card-body">
    <div class="certificate-preview mb-3">
      <img src="@Model.CertificateImageUrl" alt="Certificate preview" class="img-fluid" />
    </div>
    <p class="text-muted small">@Model.Caption</p>
  </div>
  <div class="card-footer">
    <div class="d-flex gap-2">
      <a href="@Model.DownloadUrl" class="btn btn-primary" download>
        <i class="fas fa-download me-2"></i>Download PDF
      </a>
      <button type="button" class="btn btn-outline-secondary">
        <i class="fas fa-share-alt me-2"></i>Share
      </button>
      <a href="@Model.VerifyUrl" class="btn btn-outline-secondary" target="_blank">
        <i class="fas fa-check-circle me-2"></i>Verify
      </a>
    </div>
  </div>
</div>
```

**Razor Implementation:**
- **Partial:** `_CertificatePreviewCard.cshtml`
- **Model:** `CertificatePreviewViewModel`
- **ViewComponent:** `CertificatePreviewViewComponent`

**Accessibility:**
- Certificate image with alt text describing recipient and course
- Download link with descriptive text and download attribute
- Action buttons with icons and text labels (not icon-only)
- Keyboard accessible
- Share dialog modal accessible (if implemented)

---

### 10. Dashboard Widget Cards (Observed)

**Purpose:** Display metrics, stats, and quick actions on dashboard pages.

**Evidence:** Inferred from Student dashboard (1:306), Admin dashboard (1:1413) dashboard content frames.

**Design Properties:**
- Compact rectangular cards
- Icon or graphic
- Metric value (large number)
- Metric label (descriptive text)
- Optional sparkline or mini chart
- Optional action link

**Variants:**
- Stat card (number + label)
- Chart card (graph + title)
- Action card (CTA + description)
- List card (recent items)

**States:**
- Default
- Loading (skeleton or spinner)
- Empty state (no data message)

**Design Tokens:**
- Background: `#FFFFFF`
- Border: TBD (subtle)
- Border radius: 8px
- Padding: TBD (likely 16-24px)
- Metric font size: TBD (large, 24-32px)
- Label font size: TBD (small, 12-14px)

**Bootstrap 5 Implementation:**
```html
<div class="card dashboard-widget">
  <div class="card-body">
    <div class="d-flex align-items-center mb-3">
      <div class="widget-icon me-3">
        <i class="fas fa-graduation-cap"></i>
      </div>
      <div>
        <h2 class="mb-0">@Model.Value</h2>
        <p class="text-muted mb-0">@Model.Label</p>
      </div>
    </div>
    @if (!string.IsNullOrEmpty(Model.ActionUrl)) {
      <a href="@Model.ActionUrl" class="btn btn-sm btn-link">@Model.ActionText →</a>
    }
  </div>
</div>
```

**Razor Implementation:**
- **Partial:** `_DashboardWidget.cshtml`
- **Model:** `DashboardWidgetViewModel`
- **ViewComponent:** `DashboardWidgetViewComponent` for metrics calculation

**Accessibility:**
- Descriptive heading for metric
- Icon as decorative (aria-hidden) if label is descriptive
- Link text descriptive ("View all courses", not "View all")
- Color contrast for text and icons

---

## Form Components

### 11. Text Input Field (Observed)

**Purpose:** Single-line text input for forms (email, name, search, etc.).

**Evidence:** Observed in all authentication screens, enrollment forms, profile settings.

**Design Properties:**
- Full width or defined width
- Label above input
- Placeholder text (optional)
- Border style (likely 1px solid)
- Border radius: 8px (consistent with buttons)
- Padding: TBD (likely 10-12px)
- Focus state (border color change to primary)
- Error state (red border, error message below)

**Variants:**
- Text (default)
- Email
- Password (with show/hide toggle)
- Search (with icon)
- Disabled
- Read-only

**States:**
- Default (empty)
- Filled
- Focus (active, typing)
- Error (validation failed)
- Disabled (grayed out)
- Read-only (display only)

**Design Tokens:**
- Background: `#FFFFFF`
- Border color: TBD (likely light gray)
- Border color (focus): Primary `#5B50E8`
- Border color (error): Error red (TBD)
- Text color: TBD (dark gray or black)
- Placeholder color: TBD (light gray)
- Border radius: 8px
- Font: Inter, TBD size
- Padding: TBD

**Bootstrap 5 Implementation:**
```html
<div class="mb-3">
  <label for="email" class="form-label">Email address</label>
  <input 
    type="email" 
    class="form-control @(Model.HasError ? "is-invalid" : "")" 
    id="email" 
    name="email" 
    placeholder="you@example.com"
    value="@Model.Value"
    required />
  @if (Model.HasError) {
    <div class="invalid-feedback">@Model.ErrorMessage</div>
  }
  @if (!string.IsNullOrEmpty(Model.HelpText)) {
    <div class="form-text">@Model.HelpText</div>
  }
</div>
```

**Razor Implementation:**
- Use ASP.NET Core Tag Helpers
- **Tag Helper:** `<input asp-for="Email" class="form-control" />`
- **Validation:** `<span asp-validation-for="Email" class="text-danger"></span>`
- **ViewComponent (complex inputs):** `FormInputViewComponent`

**Accessibility:**
- Associated label with `for` attribute
- Required fields marked with `required` attribute
- Error messages associated with input via `aria-describedby`
- Placeholder text not replacement for label
- Focus visible indicator
- Autocomplete attributes for common fields (`autocomplete="email"`)

---

### 12. Checkbox and Radio Buttons (Observed)

**Purpose:** Selection controls for forms and settings.

**Evidence:** Observed in Create Account (terms acceptance), Enrollment forms (payment method selection), Settings (preferences).

**Design Properties:**
- Custom styled (not browser default)
- Checkmark icon or filled circle indicator
- Label positioned to right of control
- Adequate spacing between multiple options
- Focus ring on keyboard navigation

**Variants:**
- Checkbox (multiple selection)
- Radio button (single selection)
- Toggle switch (proposed for boolean settings)

**States:**
- Unchecked/unselected
- Checked/selected
- Focus
- Disabled
- Error (for required groups)

**Design Tokens:**
- Unchecked border: TBD (gray)
- Checked background: Primary `#5B50E8`
- Checkmark color: `#FFFFFF`
- Size: TBD (likely 18-20px)
- Border radius: 4px (checkbox), 50% (radio)
- Label spacing: TBD (8-12px)

**Bootstrap 5 Implementation:**
```html
<!-- Checkbox -->
<div class="form-check mb-2">
  <input 
    class="form-check-input" 
    type="checkbox" 
    id="terms" 
    name="terms" 
    required />
  <label class="form-check-label" for="terms">
    I agree to the Terms of Service
  </label>
</div>

<!-- Radio group -->
<div class="mb-3">
  <label class="form-label">Payment method</label>
  <div class="form-check">
    <input class="form-check-input" type="radio" name="payment" id="card" value="card" checked />
    <label class="form-check-label" for="card">Credit/Debit Card</label>
  </div>
  <div class="form-check">
    <input class="form-check-input" type="radio" name="payment" id="paypal" value="paypal" />
    <label class="form-check-label" for="paypal">PayPal</label>
  </div>
</div>
```

**Razor Implementation:**
- **Tag Helpers:** `<input asp-for="AcceptTerms" type="checkbox" />`
- Use Bootstrap's `.form-check` classes
- **Validation:** `<span asp-validation-for="AcceptTerms"></span>`

**Accessibility:**
- Label associated with input
- Radio groups wrapped in `<fieldset>` with `<legend>`
- Required attribute for mandatory checkboxes
- Focus visible indicator
- Error messages for validation
- Sufficient touch target size (minimum 44×44px including label)

---

### 13. Select Dropdown (Observed)

**Purpose:** Choose one option from a list (country, timezone, category, etc.).

**Evidence:** Observed in Profile settings, Enrollment forms (country selection), Course filters.

**Design Properties:**
- Matches text input styling
- Border radius: 8px
- Dropdown arrow icon on right
- Full width or defined width
- Searchable variant (proposed for long lists)

**Variants:**
- Default dropdown
- Multi-select (proposed, with checkboxes)
- Searchable/filterable (proposed, with autocomplete)

**States:**
- Closed (default)
- Open (dropdown visible)
- Focus
- Selected (option chosen)
- Disabled
- Error

**Design Tokens:**
- Background: `#FFFFFF`
- Border: TBD (matches input)
- Border (focus): Primary `#5B50E8`
- Dropdown icon: TBD
- Selected item background: TBD (light blue tint)
- Border radius: 8px
- Font: Inter

**Bootstrap 5 Implementation:**
```html
<div class="mb-3">
  <label for="country" class="form-label">Country</label>
  <select class="form-select" id="country" name="country" required>
    <option value="">Select your country</option>
    <option value="US">United States</option>
    <option value="UK">United Kingdom</option>
    <!-- More options -->
  </select>
  <div class="invalid-feedback">Please select a country.</div>
</div>
```

**Razor Implementation:**
- **Tag Helper:** `<select asp-for="CountryCode" asp-items="Model.Countries" class="form-select"></select>`
- **Validation:** `<span asp-validation-for="CountryCode"></span>`
- **For searchable:** Use library like Select2 or Choices.js

**Accessibility:**
- Label associated with select
- First option as placeholder with `value=""`
- Required attribute if mandatory
- Keyboard navigation (Arrow keys, type-to-search)
- Focus visible indicator
- Error messages announced to screen readers

---

### 14. Textarea (Observed)

**Purpose:** Multi-line text input for longer content (bio, comments, questions, etc.).

**Evidence:** Observed in Profile settings (bio), Course discussion (new question/reply), Contact form (message).

**Design Properties:**
- Matches text input styling
- Multiple rows (3-5 default)
- Resizable vertically (browser default or CSS controlled)
- Character counter (proposed for limited fields)
- Border radius: 8px

**Variants:**
- Default (plain)
- With character counter
- Rich text editor (proposed for course content, announcements)

**States:**
- Default (empty)
- Filled
- Focus
- Error
- Disabled

**Design Tokens:**
- Same as text input
- Min height: TBD (likely 80-100px for 3-4 rows)

**Bootstrap 5 Implementation:**
```html
<div class="mb-3">
  <label for="bio" class="form-label">Biography</label>
  <textarea 
    class="form-control" 
    id="bio" 
    name="bio" 
    rows="4" 
    maxlength="500"
    placeholder="Tell us about yourself...">@Model.Bio</textarea>
  @if (Model.ShowCharCounter) {
    <div class="form-text text-end">
      <span id="bioCounter">0</span> / 500 characters
    </div>
  }
  <span asp-validation-for="Bio" class="text-danger"></span>
</div>
```

**Razor Implementation:**
- **Tag Helper:** `<textarea asp-for="Bio" class="form-control" rows="4"></textarea>`
- **Validation:** `<span asp-validation-for="Bio"></span>`
- **Rich text:** Integrate CKEditor, TinyMCE, or Quill.js

**Accessibility:**
- Label associated with textarea
- Character counter announced to screen readers (aria-live)
- Placeholder not replacement for label
- Focus visible indicator
- Resize handle accessible via keyboard

---

## Table Components

### 15. Data Table (Observed)

**Purpose:** Display tabular data with sorting, filtering, pagination (Grades, Submissions, User management).

**Evidence:** Observed in Student grades (1:1867 "Submissions table"), Admin dashboard (inferred). Dimensions: 1184×923px with 15 children (likely header + 14 rows).

**Design Properties:**
- Full width responsive
- Sticky header (proposed)
- Alternating row colors (optional)
- Sortable column headers (arrow indicators)
- Row hover effect
- Action buttons in last column (Edit, Delete, View)
- Pagination controls below table

**Variants:**
- Simple table (read-only)
- Interactive table (sortable, filterable)
- Editable table (inline editing)
- Selectable rows (checkboxes)

**States:**
- Default
- Loading (skeleton rows)
- Empty (no data message)
- Sorted (column highlighted)
- Row hover
- Row selected

**Design Tokens:**
- Background: `#FFFFFF`
- Header background: TBD (light gray)
- Border color: TBD (light gray)
- Alternating row background: TBD (very light gray)
- Hover background: TBD (light blue tint)
- Selected row: TBD (primary light tint)
- Text color: TBD
- Header font weight: 600
- Cell padding: TBD

**Bootstrap 5 Implementation:**
```html
<div class="table-responsive">
  <table class="table table-hover">
    <thead>
      <tr>
        <th scope="col">
          <a href="?sort=name">Student Name <i class="fas fa-sort"></i></a>
        </th>
        <th scope="col">Assignment</th>
        <th scope="col">Grade</th>
        <th scope="col">Submitted</th>
        <th scope="col">Actions</th>
      </tr>
    </thead>
    <tbody>
      @foreach (var submission in Model.Submissions) {
        <tr>
          <td>@submission.StudentName</td>
          <td>@submission.AssignmentTitle</td>
          <td><span class="badge bg-success">@submission.Grade</span></td>
          <td>@submission.SubmittedDate.ToString("MMM dd, yyyy")</td>
          <td>
            <a href="/submissions/@submission.Id" class="btn btn-sm btn-outline-primary">View</a>
          </td>
        </tr>
      }
    </tbody>
  </table>
</div>

<!-- Pagination -->
@await Html.PartialAsync("_Pagination", Model.PaginationInfo)
```

**Razor Implementation:**
- **Partial:** `_DataTable.cshtml` (generic table partial)
- **Model:** `DataTableViewModel<T>` with columns configuration, data, sorting
- **ViewComponent:** `DataTableViewComponent` for complex tables
- **For client-side features:** Use DataTables.js or similar library

**Accessibility:**
- Semantic `<table>`, `<thead>`, `<tbody>`, `<th>`, `<td>` elements
- `scope="col"` on column headers
- Caption or aria-label describing table purpose
- Sortable headers with accessible labels (not icon-only)
- Action buttons with descriptive text or aria-label
- Keyboard navigation (Tab through interactive elements)
- ARIA live region for dynamic updates (sorting, filtering)

---

### 16. Table Views Toggle (Observed)

**Purpose:** Switch between different table views or layouts (All, Pending, Graded, etc.).

**Evidence:** Observed in Submissions table (1:1868 "Table views", 1184×53px, 2 children).

**Design Properties:**
- Horizontal button group or tabs
- Compact height (53px includes padding)
- Active view highlighted
- Count badges (optional)

**Variants:**
- Button group style
- Tab style
- Dropdown (for many views on mobile)

**States:**
- Active (selected view)
- Inactive
- Hover

**Design Tokens:**
- Active background: Primary `#5B50E8` or light tint
- Inactive background: Transparent or light gray
- Text color: TBD
- Border radius: 8px (or 8px on outer ends only)
- Padding: TBD

**Bootstrap 5 Implementation:**
```html
<ul class="nav nav-tabs mb-3" role="tablist">
  <li class="nav-item" role="presentation">
    <button class="nav-link active" data-bs-toggle="tab" data-bs-target="#all">
      All <span class="badge bg-secondary ms-1">45</span>
    </button>
  </li>
  <li class="nav-item" role="presentation">
    <button class="nav-link" data-bs-toggle="tab" data-bs-target="#pending">
      Pending <span class="badge bg-warning ms-1">12</span>
    </button>
  </li>
  <li class="nav-item" role="presentation">
    <button class="nav-link" data-bs-toggle="tab" data-bs-target="#graded">
      Graded <span class="badge bg-success ms-1">33</span>
    </button>
  </li>
</ul>
```

**Razor Implementation:**
- **Partial:** `_TableViewToggle.cshtml`
- **Model:** `TableViewToggleViewModel` with view options and counts
- Use Bootstrap tabs or button group

**Accessibility:**
- Use `role="tablist"`, `role="tab"`, `aria-selected`
- Keyboard navigation (Arrow keys)
- Active tab clearly indicated (not just color)
- Count badges accessible (not essential info if icon-only)

---

## Badge & Tag Components

### 17. Status Badges (Observed)

**Purpose:** Display status, category, or label (enrollment status, course difficulty, completion percentage).

**Evidence:** Inferred from multiple screens (course cards, tables, profile). Common UI pattern.

**Design Properties:**
- Small rounded rectangle
- Background color indicates status
- White or contrasting text
- Uppercase or regular case text
- Inline with text or standalone

**Variants:**
- Primary (purple background)
- Success (green: completed, approved)
- Warning (yellow/orange: pending, in progress)
- Danger (red: failed, overdue)
- Secondary (gray: draft, inactive)
- Info (blue: new, info)

**States:**
- Static (non-interactive)
- Interactive (clickable filter)

**Design Tokens:**
- Background colors: TBD (semantic colors)
- Text color: `#FFFFFF` or dark for light backgrounds
- Border radius: TBD (likely 4-6px for small badge)
- Padding: TBD (small, 4-8px horizontal)
- Font size: TBD (small, 11-12px)
- Font weight: 600 (Semi Bold)

**Bootstrap 5 Implementation:**
```html
<span class="badge bg-success">Completed</span>
<span class="badge bg-warning text-dark">In Progress</span>
<span class="badge bg-danger">Overdue</span>
<span class="badge bg-secondary">Draft</span>
<span class="badge bg-primary">Enrolled</span>
```

**Razor Implementation:**
- **Helper Method:** `Html.StatusBadge(status, label)`
- **ViewComponent:** `StatusBadgeViewComponent` for complex logic
- Use Bootstrap badge classes with custom colors

**Accessibility:**
- Text descriptive (not just color)
- If interactive (filter), use `<button>` or `<a>`
- Sufficient color contrast (4.5:1 minimum)
- Screen reader announcement of status

---

### 18. Skill/Category Tags (Observed)

**Purpose:** Display course tags, skills, or categories (filterable or informational).

**Evidence:** Observed in Course cards, Course detail pages (inferred).

**Design Properties:**
- Similar to badges but typically larger
- Outlined style or subtle background
- Rounded corners
- Displayed as inline chips
- Remove button (X) if editable

**Variants:**
- Read-only (display only)
- Removable (with X button)
- Clickable (filter or navigate)

**States:**
- Default
- Hover (if interactive)
- Active/selected (in filter context)

**Design Tokens:**
- Background: TBD (light gray or transparent)
- Border: TBD (gray)
- Text color: TBD (dark gray)
- Border radius: TBD (12-16px for pill shape)
- Padding: TBD (8-12px horizontal)
- Font size: TBD (13-14px)

**Bootstrap 5 Implementation:**
```html
<!-- Read-only tags -->
<div class="tags">
  <span class="badge rounded-pill bg-light text-dark border">Web Development</span>
  <span class="badge rounded-pill bg-light text-dark border">JavaScript</span>
  <span class="badge rounded-pill bg-light text-dark border">React</span>
</div>

<!-- Removable tags -->
<div class="tags">
  <span class="badge rounded-pill bg-light text-dark border">
    Python
    <button type="button" class="btn-close btn-close-sm ms-1" aria-label="Remove Python tag"></button>
  </span>
</div>

<!-- Clickable filter tags -->
<a href="/courses?tag=javascript" class="badge rounded-pill bg-light text-dark border text-decoration-none">
  JavaScript
</a>
```

**Razor Implementation:**
- **Partial:** `_Tags.cshtml`
- **Model:** `TagsViewModel` with tag list and interaction mode
- **ViewComponent:** `TagsViewComponent`

**Accessibility:**
- Remove button with descriptive aria-label
- Clickable tags as links or buttons with clear purpose
- Keyboard accessible
- Focus visible

---

## Authentication Components

### 19. Authentication Card Container (Observed)

**Purpose:** Centered card container for authentication forms (Sign In, Create Account, Reset Password, etc.).

**Evidence:** Observed in all 18 authentication screens. Dimensions vary: 440-536px width, 619-811px height depending on form.

**Design Properties:**
- Centered horizontally and vertically
- White background card with shadow
- Border radius: 8px
- Contains logo/brand, form title, form fields, submit button, footer links
- Responsive width (narrower on mobile)

**Variants:**
- Sign In
- Create Account
- Password Recovery
- Reset Password
- Email Verification
- Onboarding

**States:**
- Default (form ready)
- Submitting (button loading)
- Success (confirmation message)
- Error (error message displayed)

**Design Tokens:**
- Background: `#FFFFFF`
- Shadow: TBD (medium elevation)
- Border radius: 8px
- Max width: 440-536px depending on content
- Padding: TBD (likely 32-48px)

**Bootstrap 5 Implementation:**
```html
<div class="auth-container d-flex align-items-center justify-content-center min-vh-100">
  <div class="card auth-card shadow-sm">
    <div class="card-body p-4 p-md-5">
      <div class="text-center mb-4">
        <img src="/images/logo.svg" alt="EduHub" class="auth-logo mb-3" />
        <h1 class="h3 mb-2">@Model.Title</h1>
        @if (!string.IsNullOrEmpty(Model.Subtitle)) {
          <p class="text-muted">@Model.Subtitle</p>
        }
      </div>
      
      @* Form content *@
      
      <div class="auth-footer mt-4 text-center">
        @* Footer links *@
      </div>
    </div>
  </div>
</div>
```

**Razor Implementation:**
- **Layout:** `_AuthLayout.cshtml` (separate from main site layout)
- **Partial:** `_AuthCard.cshtml` for card structure
- **Views:** Individual views for Sign In, Register, etc.

**Accessibility:**
- Landmark roles appropriate (`<main>`, `<form>`)
- Heading hierarchy (H1 for form title)
- Form validation and error messages
- Keyboard navigation
- Focus management (auto-focus first field)

---

### 20. Authentication Navigation (Observed)

**Purpose:** Toggle between Sign In and Create Account, or link to alternative auth actions.

**Evidence:** Observed in auth screens (6:98 "Authentication navigation", 440×52px, 2 children).

**Design Properties:**
- Text links or button group
- Positioned at top of auth form
- "New user? Sign up" or "Already have an account? Sign in"
- Compact, single row

**Variants:**
- Link style (text link)
- Tab style (active/inactive tabs)

**States:**
- Active (current form)
- Inactive (link to other form)
- Hover

**Design Tokens:**
- Text color: TBD (muted for inactive, primary for active)
- Link color: Primary `#5B50E8`
- Font size: TBD (14-15px)
- Spacing: TBD

**Bootstrap 5 Implementation:**
```html
<div class="auth-nav text-center mb-3">
  <span class="text-muted">Already have an account?</span>
  <a href="/signin" class="ms-1">Sign in</a>
</div>
```

**Razor Implementation:**
- **Partial:** `_AuthNav.cshtml`
- **Model:** `AuthNavViewModel` with current page, link text
- Conditionally render based on current auth page

**Accessibility:**
- Descriptive link text
- Keyboard accessible
- Clear visual distinction between current and link

---

### 21. Brand Canvas / Side Panel (Observed)

**Purpose:** Visual branding panel alongside authentication forms (desktop/tablet only).

**Evidence:** Observed in auth screens (6:3 "EduHub brand canvas", 720×1024px on desktop). Contains dashboard preview, marketing messaging.

**Design Properties:**
- Left or right half of screen
- Background color or gradient (likely purple based on primary color)
- Contains EduHub logo, tagline, dashboard preview image
- Hidden on mobile (form takes full width)

**Variants:**
- Desktop (720px, full height)
- Tablet (narrower, 768px screen)
- Mobile (hidden)

**Design Tokens:**
- Background: TBD (gradient or solid color, likely purple-based)
- Text color: `#FFFFFF` (white on dark background)
- Preview image: Dashboard mockup

**Bootstrap 5 Implementation:**
```html
<div class="row g-0 min-vh-100">
  <div class="col-lg-6 d-none d-lg-block auth-brand-panel">
    <div class="d-flex flex-column justify-content-center h-100 p-5">
      <img src="/images/logo-white.svg" alt="EduHub" class="mb-4" />
      <h2 class="text-white mb-3">Learn at your own pace</h2>
      <p class="text-white-50 mb-4">Join thousands of students mastering new skills.</p>
      <img src="/images/dashboard-preview.png" alt="" class="img-fluid rounded shadow-lg" />
    </div>
  </div>
  <div class="col-lg-6">
    @* Auth form *@
  </div>
</div>
```

**Razor Implementation:**
- **Layout:** Part of `_AuthLayout.cshtml`
- **Responsive:** Use Bootstrap grid classes (d-none d-lg-block)

**Accessibility:**
- Decorative images with empty alt or aria-hidden
- Text content accessible
- Not essential for form completion (mobile users don't see it)

---

## Progress Indicators

### 22. Progress Bar (Observed)

**Purpose:** Show course completion, enrollment step, or loading progress.

**Evidence:** Observed in Course cards (enrolled state), Course player (lesson progress), Enrollment flow (step indicator).

**Design Properties:**
- Horizontal bar
- Background color (gray)
- Fill color (primary purple)
- Height: TBD (likely 4-8px for subtle, 12-16px for prominent)
- Border radius: TBD (matches theme, likely 4px)
- Percentage label (optional)

**Variants:**
- Thin (course cards)
- Thick (enrollment steps)
- With label (percentage or fraction)
- Indeterminate (loading, no progress value)

**States:**
- Empty (0%)
- Partial (1-99%)
- Complete (100%, may change color to success green)
- Indeterminate (animated)

**Design Tokens:**
- Background: TBD (light gray)
- Fill color: Primary `#5B50E8`
- Fill color (complete): Success green (TBD)
- Height: 6px (thin), 16px (thick)
- Border radius: 4px
- Animation: TBD (for indeterminate)

**Bootstrap 5 Implementation:**
```html
<!-- Basic progress bar -->
<div class="progress" style="height: 6px;">
  <div class="progress-bar" role="progressbar" 
       style="width: @Model.ProgressPercent%;" 
       aria-valuenow="@Model.ProgressPercent" 
       aria-valuemin="0" 
       aria-valuemax="100"></div>
</div>

<!-- With label -->
<div class="progress" style="height: 16px;">
  <div class="progress-bar" role="progressbar" 
       style="width: @Model.ProgressPercent%;" 
       aria-valuenow="@Model.ProgressPercent" 
       aria-valuemin="0" 
       aria-valuemax="100">
    @Model.ProgressPercent%
  </div>
</div>

<!-- Indeterminate (loading) -->
<div class="progress">
  <div class="progress-bar progress-bar-striped progress-bar-animated" 
       role="progressbar" style="width: 100%"></div>
</div>
```

**Razor Implementation:**
- **Tag Helper:** `<progress-bar percentage="Model.Progress" />`
- **Partial:** `_ProgressBar.cshtml`
- **Model:** `ProgressBarViewModel` with percentage, label options

**Accessibility:**
- Use semantic `role="progressbar"`
- `aria-valuenow`, `aria-valuemin`, `aria-valuemax` attributes
- Label or description nearby explaining what progress represents
- Completion announced to screen readers (aria-live)

---

### 23. Enrollment Step Indicator (Observed)

**Purpose:** Multi-step enrollment/checkout progress indicator.

**Evidence:** Observed in Enrollment flow screens (EP-01 through EP-12). Labeled "Track overview" (304-343px width, 96px height, 3 children).

**Design Properties:**
- Horizontal step indicator
- 4 steps: Select Courses → Personal Info → Payment → Confirmation
- Current step highlighted
- Completed steps marked (checkmark)
- Future steps grayed out or outlined
- Connecting lines between steps

**Variants:**
- Desktop (horizontal, all steps visible)
- Mobile (may show current step only or vertical)

**States:**
- Completed (previous steps, checkmark)
- Active (current step, highlighted)
- Upcoming (future steps, inactive)

**Design Tokens:**
- Completed color: Success green (TBD) or primary
- Active color: Primary `#5B50E8`
- Inactive color: Light gray (TBD)
- Connecting line: Light gray, solid/dashed
- Icon size: TBD (20-24px)
- Font size: TBD (13-14px)

**Bootstrap 5 Implementation:**
```html
<div class="enrollment-steps mb-4">
  <div class="d-flex justify-content-between align-items-center">
    @foreach (var step in Model.Steps) {
      <div class="step @(step.IsCompleted ? "completed" : "") @(step.IsActive ? "active" : "")">
        <div class="step-icon">
          @if (step.IsCompleted) {
            <i class="fas fa-check"></i>
          } else {
            <span>@step.Number</span>
          }
        </div>
        <div class="step-label">@step.Label</div>
      </div>
      @if (!step.IsLast) {
        <div class="step-connector"></div>
      }
    }
  </div>
</div>
```

**Razor Implementation:**
- **ViewComponent:** `EnrollmentStepsViewComponent`
- **Model:** `EnrollmentStepsViewModel` with current step, step list
- **Location:** `EduHub.Web/ViewComponents/EnrollmentSteps/`

**Accessibility:**
- Use `<ol>` for step list (ordered)
- `aria-current="step"` on active step
- Descriptive labels for each step
- Visual indicators supplemented with text (not icon-only)
- Keyboard navigation if interactive

---

### 24. Loading Spinner (Proposed)

**Purpose:** Indicate loading state for async operations (page load, form submit, content fetch).

**Evidence:** Not explicitly designed in Figma, but essential UI pattern.

**Design Properties:**
- Circular spinner
- Primary color `#5B50E8` or neutral gray
- Multiple sizes (small for buttons, medium for content areas, large for page loads)
- Smooth animation

**Variants:**
- Small (16×16px, inline)
- Medium (32×32px, content area)
- Large (48×48px, full page overlay)
- With text ("Loading...", "Processing...")

**States:**
- Spinning (active)
- Hidden (not loading)

**Design Tokens:**
- Color: Primary `#5B50E8` or gray
- Size: 16px (sm), 32px (md), 48px (lg)
- Border width: 2-3px
- Animation speed: TBD (1-2s)

**Bootstrap 5 Implementation:**
```html
<!-- Small spinner (button) -->
<button class="btn btn-primary" disabled>
  <span class="spinner-border spinner-border-sm me-2" role="status" aria-hidden="true"></span>
  Loading...
</button>

<!-- Medium spinner (content area) -->
<div class="text-center py-5">
  <div class="spinner-border text-primary" role="status">
    <span class="visually-hidden">Loading...</span>
  </div>
</div>

<!-- Large spinner (page overlay) -->
<div class="loading-overlay">
  <div class="spinner-border spinner-border-lg text-primary" role="status">
    <span class="visually-hidden">Loading page...</span>
  </div>
</div>
```

**Razor Implementation:**
- **Partial:** `_LoadingSpinner.cshtml`
- **Tag Helper:** `<loading-spinner size="medium" />`
- Use Bootstrap spinner classes

**Accessibility:**
- `role="status"` on spinner
- Visually hidden text for screen readers
- `aria-busy="true"` on loading container
- Avoid infinite spinners (timeout, error handling)

---

## Dialog & Modal Components

### 25. Modal Dialog (Proposed)

**Purpose:** Display focused content, confirmations, or forms in overlay (delete confirmation, share dialog, preview, etc.).

**Evidence:** Not explicitly designed in Figma but required for interactions (share certificate, delete confirmation, filters, etc.).

**Design Properties:**
- Centered overlay
- White background card
- Semi-transparent backdrop
- Border radius: 8px
- Shadow: strong (high elevation)
- Header (title, close button)
- Body (content)
- Footer (action buttons)

**Variants:**
- Small (alerts, confirmations)
- Medium (forms, content)
- Large (rich content, previews)
- Full-screen (mobile, complex workflows)

**States:**
- Closed (hidden)
- Opening (fade in animation)
- Open (visible, focus trapped)
- Closing (fade out animation)

**Design Tokens:**
- Background: `#FFFFFF`
- Backdrop: Black at 50% opacity
- Border radius: 8px
- Shadow: TBD (strong elevation)
- Max width: 500px (sm), 800px (md), 1140px (lg)
- Padding: TBD (24-32px)

**Bootstrap 5 Implementation:**
```html
<!-- Trigger button -->
<button type="button" class="btn btn-primary" data-bs-toggle="modal" data-bs-target="#shareModal">
  Share Certificate
</button>

<!-- Modal -->
<div class="modal fade" id="shareModal" tabindex="-1" aria-labelledby="shareModalLabel" aria-hidden="true">
  <div class="modal-dialog modal-dialog-centered">
    <div class="modal-content">
      <div class="modal-header">
        <h5 class="modal-title" id="shareModalLabel">Share Certificate</h5>
        <button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button>
      </div>
      <div class="modal-body">
        @* Modal content *@
      </div>
      <div class="modal-footer">
        <button type="button" class="btn btn-secondary" data-bs-dismiss="modal">Cancel</button>
        <button type="button" class="btn btn-primary">Share</button>
      </div>
    </div>
  </div>
</div>
```

**Razor Implementation:**
- **Partial:** `_Modal.cshtml` (generic modal template)
- **ViewComponent:** `ModalViewComponent` for complex modals
- Use Bootstrap's modal JavaScript

**Accessibility:**
- Focus trapped within modal when open
- Keyboard navigation (Tab, Escape to close)
- `role="dialog"` and `aria-labelledby` attributes
- Return focus to trigger button on close
- Backdrop dismissible (but offer explicit close button)
- Mobile-friendly touch targets

---

### 26. Toast Notification (Proposed)

**Purpose:** Temporary non-blocking notification for success, error, or info messages (enrollment success, save success, error alerts).

**Evidence:** Not in Figma but essential feedback pattern.

**Design Properties:**
- Small rectangular notification
- Positioned at top-right or bottom-right of viewport
- Auto-dismiss after 3-5 seconds
- Close button for manual dismissal
- Icon indicating message type
- Slide-in animation

**Variants:**
- Success (green, checkmark icon)
- Error (red, X icon)
- Warning (yellow, exclamation icon)
- Info (blue, info icon)

**States:**
- Hidden
- Showing (slide in)
- Visible
- Hiding (slide out)

**Design Tokens:**
- Background: Semantic colors (TBD)
- Text color: `#FFFFFF` or dark for contrast
- Icon size: TBD (20-24px)
- Border radius: 8px
- Padding: TBD (12-16px)
- Shadow: Medium elevation
- Width: TBD (280-350px)

**Bootstrap 5 Implementation:**
```html
<div class="toast-container position-fixed top-0 end-0 p-3">
  <div class="toast align-items-center text-white bg-success border-0" role="alert" aria-live="polite" aria-atomic="true">
    <div class="d-flex">
      <div class="toast-body">
        <i class="fas fa-check-circle me-2"></i>
        Your changes have been saved successfully.
      </div>
      <button type="button" class="btn-close btn-close-white me-2 m-auto" data-bs-dismiss="toast" aria-label="Close"></button>
    </div>
  </div>
</div>
```

**Razor Implementation:**
- **Partial:** `_Toast.cshtml`
- **JavaScript:** Toast trigger and auto-dismiss logic
- **TempData:** Store toast messages across redirects
- **Helper:** `ToastHelper.Success("Message")` in controllers

**Accessibility:**
- `role="alert"` for errors, `role="status"` for success
- `aria-live="assertive"` (errors) or `"polite"` (success)
- Icon supplemented with text (not icon-only)
- Close button accessible
- Announced to screen readers

---

## Pagination & Filter Components

### 27. Pagination (Observed)

**Purpose:** Navigate through multiple pages of content (course lists, tables, search results).

**Evidence:** Observed in Page navigation (1:2162, 359×32px, 7 children). Likely shows page numbers, prev/next buttons.

**Design Properties:**
- Horizontal button group
- Current page highlighted
- Previous/Next buttons
- Ellipsis for large page counts
- Compact size (32px height)

**Variants:**
- Full (all page numbers visible)
- Condensed (1 2 3 ... 10 11 12 ... 50)
- Simple (just Prev/Next)

**States:**
- Current page (active, highlighted)
- Other pages (clickable)
- Disabled (Prev on first page, Next on last page)

**Design Tokens:**
- Active background: Primary `#5B50E8`
- Active text: `#FFFFFF`
- Inactive background: Transparent or light gray
- Inactive text: TBD (dark gray)
- Border: TBD (light gray)
- Border radius: 8px (or 8px on outer ends only)
- Size: 32×32px per button (approximate)

**Bootstrap 5 Implementation:**
```html
<nav aria-label="Page navigation">
  <ul class="pagination justify-content-center">
    <li class="page-item @(Model.CurrentPage == 1 ? "disabled" : "")">
      <a class="page-link" href="?page=@(Model.CurrentPage - 1)" aria-label="Previous">
        <span aria-hidden="true">&laquo;</span>
      </a>
    </li>
    @for (int i = 1; i <= Model.TotalPages; i++) {
      <li class="page-item @(i == Model.CurrentPage ? "active" : "")">
        <a class="page-link" href="?page=@i">@i</a>
      </li>
    }
    <li class="page-item @(Model.CurrentPage == Model.TotalPages ? "disabled" : "")">
      <a class="page-link" href="?page=@(Model.CurrentPage + 1)" aria-label="Next">
        <span aria-hidden="true">&raquo;</span>
      </a>
    </li>
  </ul>
</nav>
```

**Razor Implementation:**
- **Partial:** `_Pagination.cshtml`
- **Model:** `PaginationViewModel` with current page, total pages, page size
- **Tag Helper:** `<pagination asp-for="Model.Courses" />`

**Accessibility:**
- `<nav>` element with `aria-label="Page navigation"`
- Current page with `aria-current="page"`
- Disabled state with `aria-disabled="true"`
- Descriptive prev/next labels (not just arrows)
- Keyboard accessible

---

### 28. Filter Panel (Observed)

**Purpose:** Filter and search course listings, tables, or search results (by category, price, rating, difficulty).

**Evidence:** Inferred from Course directory (1:2), Course discovery sections. Common pattern in content browsing.

**Design Properties:**
- Sidebar or top panel
- Multiple filter sections (collapsible)
- Checkboxes, radio buttons, sliders, dropdowns
- "Apply Filters" and "Clear All" buttons
- Active filter count indicator

**Variants:**
- Sidebar (desktop)
- Top panel (desktop)
- Drawer/offcanvas (mobile)
- Inline (simple filters)

**States:**
- Expanded (sections open)
- Collapsed (sections closed)
- Active filters applied (count badge)
- Loading (fetching filtered results)

**Design Tokens:**
- Background: `#FFFFFF` or light gray
- Section header background: TBD
- Border: TBD (light gray dividers)
- Filter count badge: Primary `#5B50E8`
- Border radius: 8px (panel container)

**Bootstrap 5 Implementation:**
```html
<aside class="filter-panel">
  <div class="d-flex justify-content-between align-items-center mb-3">
    <h3 class="h5 mb-0">Filters</h3>
    <button type="button" class="btn btn-link btn-sm">Clear All</button>
  </div>
  
  <!-- Filter sections (accordion) -->
  <div class="accordion" id="filterAccordion">
    <div class="accordion-item">
      <h2 class="accordion-header">
        <button class="accordion-button" data-bs-toggle="collapse" data-bs-target="#categoryFilter">
          Category
        </button>
      </h2>
      <div id="categoryFilter" class="accordion-collapse collapse show">
        <div class="accordion-body">
          <div class="form-check">
            <input class="form-check-input" type="checkbox" id="webDev" name="category" value="web-dev" />
            <label class="form-check-label" for="webDev">Web Development</label>
          </div>
          <!-- More checkboxes -->
        </div>
      </div>
    </div>
    <!-- More filter sections -->
  </div>
  
  <button type="button" class="btn btn-primary w-100 mt-3">Apply Filters</button>
</aside>
```

**Razor Implementation:**
- **ViewComponent:** `FilterPanelViewComponent`
- **Model:** `FilterPanelViewModel` with available filters, active filters
- **Location:** `EduHub.Web/ViewComponents/FilterPanel/`
- **For mobile:** Use Bootstrap offcanvas

**Accessibility:**
- Landmark `<aside>` or `role="search"` for filter panel
- Accordion with proper ARIA
- Form elements with labels
- Clear indication of active filters
- Keyboard navigation
- Screen reader announcement when filters applied

---

## Layout Components

### 29. Container Wrapper (Observed)

**Purpose:** Consistent max-width content container across pages.

**Evidence:** Observed in public pages (Landing, About, Pricing) and workspace layouts.

**Design Properties:**
- Max width: 1200-1312px (varies by context)
- Centered horizontally
- Responsive padding on sides
- Used for public pages (wider) and workspace content (narrower with sidebar)

**Variants:**
- Full width (public homepage hero)
- Standard container (1200px, public pages)
- Workspace container (1240px with 200-240px sidebar)
- Narrow container (forms, articles, 800px max)

**Design Tokens:**
- Max width: 1200px (default), 1312px (workspace)
- Padding X: TBD (16px mobile, 24px tablet, 32px desktop)
- Margin: 0 auto (centered)

**Bootstrap 5 Implementation:**
```html
<!-- Default container -->
<div class="container">
  @RenderBody()
</div>

<!-- Fluid container (full width) -->
<div class="container-fluid">
  @RenderBody()
</div>

<!-- Custom max-width -->
<div class="container" style="max-width: 1312px;">
  @RenderBody()
</div>
```

**Razor Implementation:**
- **Layout:** `_Layout.cshtml` uses appropriate container
- **Override per page:** `@section ContainerClass { return "container-fluid"; }`
- Use Bootstrap container classes with custom CSS overrides

**Accessibility:**
- Semantic HTML5 landmarks (`<header>`, `<main>`, `<footer>`)
- Skip to content link before header
- Logical content flow

---

### 30. Workspace Layout (Observed)

**Purpose:** Standard two-column layout for authenticated workspaces (sidebar + main content).

**Evidence:** Observed in all Student, Admin workspace screens. Sidebar (200-240px) + Content (1200-1240px).

**Design Properties:**
- Left sidebar (fixed width, full height)
- Main content area (flexible width)
- Top header (optional, for breadcrumbs or user menu)
- Responsive: sidebar collapses on mobile

**Variants:**
- With top header
- Without top header (sidebar starts at top)
- Sidebar collapsed (icons only)
- Mobile (sidebar as drawer)

**Design Tokens:**
- Sidebar width: 200-240px
- Content padding: TBD
- Background colors: TBD (sidebar vs content)

**Bootstrap 5 Implementation:**
```html
<div class="d-flex">
  <!-- Sidebar -->
  <aside class="sidebar">
    @await Component.InvokeAsync("WorkspaceSidebar")
  </aside>
  
  <!-- Main content -->
  <main class="flex-grow-1">
    <div class="workspace-header">
      @await Html.PartialAsync("_PageHeading", Model.PageHeading)
    </div>
    <div class="workspace-content p-4">
      @RenderBody()
    </div>
  </main>
</div>
```

**Razor Implementation:**
- **Layout:** `_WorkspaceLayout.cshtml` for authenticated areas
- **Sections:** Define sections for page-specific content
- **ViewComponent:** `WorkspaceSidebarViewComponent`

**Accessibility:**
- Semantic landmarks (`<aside>`, `<main>`)
- Skip navigation link
- Keyboard navigation between sidebar and content
- Focus management on mobile drawer open/close

---

### 31. Footer (Observed)

**Purpose:** Site-wide footer with links, copyright, social media.

**Evidence:** Observed in public pages (Landing, About). Labeled "Footer" (390-1440px width, 1017px height on mobile, likely multi-section).

**Design Properties:**
- Multi-column layout (desktop: 4 columns)
- Link sections (Courses, Company, Support, Legal)
- Logo and social media icons
- Copyright text
- Newsletter signup (optional)
- Background color (likely dark or primary color)
- White or light text

**Variants:**
- Desktop (4 columns)
- Tablet (2 columns)
- Mobile (stacked, 1 column)

**Design Tokens:**
- Background: TBD (dark gray or primary purple)
- Text color: `#FFFFFF` or light gray
- Link color: `#FFFFFF` with hover effect
- Section padding: TBD
- Column gap: TBD

**Bootstrap 5 Implementation:**
```html
<footer class="site-footer bg-dark text-white py-5">
  <div class="container">
    <div class="row">
      <div class="col-md-3 mb-4">
        <img src="/images/logo-white.svg" alt="EduHub" class="mb-3" />
        <p class="text-white-50">Learn at your own pace</p>
        <div class="social-links">
          <a href="#" class="text-white me-3"><i class="fab fa-facebook"></i></a>
          <a href="#" class="text-white me-3"><i class="fab fa-twitter"></i></a>
          <a href="#" class="text-white me-3"><i class="fab fa-linkedin"></i></a>
        </div>
      </div>
      <div class="col-md-3 mb-4">
        <h4 class="h6 text-uppercase mb-3">Courses</h4>
        <ul class="list-unstyled">
          <li><a href="#" class="text-white-50">Browse Courses</a></li>
          <li><a href="#" class="text-white-50">Categories</a></li>
          <!-- More links -->
        </ul>
      </div>
      <!-- More columns -->
    </div>
    <hr class="border-white-50 my-4" />
    <div class="text-center text-white-50">
      <p class="mb-0">&copy; @DateTime.Now.Year EduHub. All rights reserved.</p>
    </div>
  </div>
</footer>
```

**Razor Implementation:**
- **Partial:** `_Footer.cshtml` in Shared
- **Layout:** Included in `_Layout.cshtml`
- **Model:** Optional `FooterViewModel` for dynamic links

**Accessibility:**
- Landmark `<footer>` element
- Semantic heading hierarchy for sections
- Descriptive link text
- Social media links with accessible labels
- Color contrast for text (white on dark)
- Keyboard accessible

---

## Summary

**Component Status:**
- **Observed:** 31 components documented from Figma evidence
- **Proposed:** Variations and states inferred from common patterns

**Coverage:**
- Navigation: 3 components
- Sidebars: 2 components
- Buttons: 2 components
- Cards: 3 components
- Forms: 4 components
- Tables: 2 components
- Badges: 2 components
- Authentication: 3 components
- Progress: 3 components
- Dialogs: 2 components
- Pagination/Filters: 2 components
- Layout: 3 components

**Implementation Approach:**
1. Use Bootstrap 5 as base framework
2. Customize with design tokens (CSS custom properties)
3. Create reusable Razor Partials for simple components
4. Create ViewComponents for complex, data-driven components
5. Maintain consistent naming: `_ComponentName.cshtml` (Partial), `ComponentNameViewComponent` (ViewComponent)
6. Location: `EduHub.Web/Views/Shared/` (Partials), `EduHub.Web/ViewComponents/` (ViewComponents)

**Next Steps:**
1. Extract complete design tokens (colors, spacing, shadows)
2. Implement shared CSS with token-based theming
3. Build ViewComponents for high-priority components
4. Create component playground/style guide page
5. Document component usage guidelines
6. Accessibility audit with assistive technologies
7. Responsive testing across devices
8. Design team validation of implementations
