# Frontend Implementation Plan

## Overview

This document defines the frontend implementation strategy for EduHub, mapping approved backend requirements to a cohesive Bootstrap 5 + Razor MVC presentation layer. The plan establishes role-based navigation, shared layouts, reusable components, CSS architecture, JavaScript organization, and feature implementation order.

**Last Updated:** 2026-11-27  
**Status:** Approved for Implementation  
**Dependencies:**
- [Functional Requirements](../requirements/functional-requirements.md)
- [Software Architecture](../architecture/02-solution-structure-and-layers.md)
- [Component Library](component-library.md)
- [Design Tokens](design-tokens.md)
- [Responsive Guidelines](responsive-guidelines.md)
- [Role Permission Matrix](../requirements/role-permission-matrix.md)

---

## Table of Contents

1. [Architecture Principles](#1-architecture-principles)
2. [Role-Based Navigation Structure](#2-role-based-navigation-structure)
3. [Razor Layouts](#3-razor-layouts)
4. [MVC Areas](#4-mvc-areas)
5. [Reusable Partial Views](#5-reusable-partial-views)
6. [ViewComponents](#6-viewcomponents)
7. [CSS Architecture](#7-css-architecture)
8. [JavaScript Organization](#8-javascript-organization)
9. [Bootstrap 5 Utilities](#9-bootstrap-5-utilities)
10. [Design Token Integration](#10-design-token-integration)
11. [Feature Implementation Order](#11-feature-implementation-order)
12. [Responsive Behavior](#12-responsive-behavior)
13. [Accessibility Verification](#13-accessibility-verification)
14. [Playwright Visual Testing Strategy](#14-playwright-visual-testing-strategy)
15. [Acceptance Criteria](#15-acceptance-criteria)

---

## 1. Architecture Principles

### 1.1 Three-Layer Separation

**Rule:** The Web layer contains no business logic (see [02-solution-structure-and-layers.md](../architecture/02-solution-structure-and-layers.md)).

| Layer | Responsibility | Forbidden |
|-------|----------------|-----------|
| **Views** | Display data, capture input | Business rules, database access, service logic |
| **Controllers** | Route requests, call services, map DTOs to view models | Pricing logic, workflow decisions, direct EF queries |
| **ViewModels** | Shape data for views | Entity references, business calculations |

**Verification:** Architecture tests enforce that `EduHub.Web` does not use `EduHub.Data.*` namespaces (NFR-ARCH-07).

### 1.2 View Model Strategy

**Every controller action returns a view model, never an entity or DTO directly.**

```csharp
// Good
public class CourseCardViewModel
{
    public int Id { get; set; }
    public string Title { get; set; }
    public string InstructorName { get; set; }
    public decimal Price { get; set; }
    public double Rating { get; set; }
    public int ReviewCount { get; set; }
    public string ThumbnailUrl { get; set; }
    public bool IsEnrolled { get; set; }
    public int? ProgressPercent { get; set; }
}

// Bad - exposing entity
public IActionResult Index()
{
    var courses = _context.Courses.ToList(); // ❌ Direct EF access
    return View(courses); // ❌ Passing entities
}

// Good - using service and view model
public async Task<IActionResult> Index(CancellationToken ct)
{
    var dto = await _catalogService.GetFeaturedCoursesAsync(ct);
    var vm = new CourseDirectoryViewModel
    {
        Courses = dto.Courses.Select(c => new CourseCardViewModel
        {
            Id = c.Id,
            Title = c.Title,
            // ... map fields
        }).ToList()
    };
    return View(vm);
}
```

### 1.3 Server-Side Validation and Authorization

**All authorization decisions happen server-side.**

```csharp
// Controller enforces role and resource ownership
[Authorize(Roles = "Instructor")]
public async Task<IActionResult> Edit(int id, CancellationToken ct)
{
    var course = await _courseService.GetCourseForEditAsync(id, ct);
    if (course == null) return NotFound();
    
    // Service checks ownership
    if (!await _courseService.UserOwnsCourseAsync(id, User.GetUserId(), ct))
        return Forbid();
    
    var vm = MapToViewModel(course);
    return View(vm);
}
```

**Views hide UI elements for usability, not security:**

```razor
@if (User.IsInRole("Instructor"))
{
    <a href="/instructor/courses/create" class="btn btn-primary">Create Course</a>
}
```

This hides the button from students, but the route itself is protected with `[Authorize(Roles = "Instructor")]`.

### 1.4 Progressive Enhancement

**Core functionality works without JavaScript. JavaScript enhances the experience.**

- Forms submit with full page refresh (baseline)
- JavaScript adds client-side validation, AJAX saves, optimistic UI updates (enhancement)
- Video player works with HTML5 `<video>` (baseline), Video.js adds features (enhancement)

---

## 2. Role-Based Navigation Structure

### 2.1 Navigation by Role

| Role | Primary Navigation | Entry Point |
|------|-------------------|-------------|
| **Guest** | Public header: Home, Browse Courses, About, Pricing, Sign In, Sign Up | `/` (Landing) |
| **Student** | Workspace sidebar: Dashboard, My Courses, Certificates, Profile | `/student/dashboard` |
| **Instructor** | Workspace sidebar: Dashboard, My Courses, Course Builder, Analytics, Q&A, Profile | `/instructor/dashboard` |
| **Admin** | Workspace sidebar: Dashboard, Users, Course Approval, Categories, Sales Reports, Settings | `/admin/dashboard` |

### 2.2 Public Navigation (Guest + Authenticated)

**Component:** `_PublicHeader.cshtml`  
**Location:** `Views/Shared/_PublicHeader.cshtml`

**Links:**
- Logo → `/` (Landing page)
- Browse Courses → `/courses` (Course directory, FR-CAT-01)
- About → `/about` (About & contact page)
- Pricing → `/pricing` (Pricing page)
- Sign In → `/signin` (AU-01)
- Sign Up → `/signup` (AU-04)

**Authenticated State:**
- Replace "Sign In / Sign Up" with user dropdown: "My Dashboard", "Profile", "Sign Out"

**Responsive:**
- Desktop (≥992px): Full horizontal navigation
- Tablet/Mobile (<992px): Hamburger menu, offcanvas drawer

**Figma Evidence:** ✅ Observed in Landing (1:6387), About (1:7116), Pricing (1:2470)

### 2.3 Student Workspace Navigation

**Component:** `_WorkspaceSidebar.cshtml` (Student variant)  
**Area:** `Student` (no Area, default controllers)  
**Location:** `Views/Shared/_WorkspaceSidebar.cshtml`

**Links:**
- Dashboard → `/student/dashboard` (SW-01)
- My Courses → `/student/courses` (Enrolled courses)
- Grades → `/student/grades` (SW-02, FR-LRN-02)
- Certificates → `/student/certificates` (SW-03, FR-CERT-07)
- Profile & Settings → `/student/profile` (SW-11, FR-AUTH-05)

**Responsive:**
- Desktop (≥992px): Fixed left sidebar, 240px width
- Tablet/Mobile (<992px): Offcanvas drawer

**Figma Evidence:** ✅ Observed in Student dashboard (1:306)

### 2.4 Instructor Workspace Navigation

**Component:** `_WorkspaceSidebar.cshtml` (Instructor variant)  
**Area:** `Instructor`  
**Location:** `Areas/Instructor/Views/Shared/_WorkspaceSidebar.cshtml`

**Links:**
- Dashboard → `/instructor/dashboard` (FR-COURSE-10)
- My Courses → `/instructor/courses` (Owned courses, FR-COURSE-01)
- Course Builder → `/instructor/courses/{id}/builder` (FR-BLD-08)
- Analytics → `/instructor/analytics` (FR-COURSE-06, FR-ANL-01-04)
- Q&A → `/instructor/qa` (FR-QA-01)
- Announcements → `/instructor/announcements` (FR-ANN-01)
- Profile & Settings → `/instructor/profile` (FR-AUTH-06)

**Responsive:** Same as Student

**Figma Evidence:** ❌ Not designed, apply Student workspace pattern

### 2.5 Admin Workspace Navigation

**Component:** `_WorkspaceSidebar.cshtml` (Admin variant)  
**Area:** `Admin`  
**Location:** `Areas/Admin/Views/Shared/_WorkspaceSidebar.cshtml`

**Links:**
- Dashboard → `/admin/dashboard` (AW-01, FR-ADM-10)
- Users → `/admin/users` (FR-ADM-01)
- Course Approval → `/admin/courses/pending` (FR-ADM-02)
- Categories & Tags → `/admin/categories` (FR-ADM-03, FR-ADM-04)
- Sales Reports → `/admin/reports/sales` (FR-ADM-05)
- Revenue Analytics → `/admin/analytics/revenue` (FR-ADM-06, FR-ANL-05)
- Platform Settings → `/admin/settings` (FR-ADM-07)

**Responsive:** Same as Student

**Figma Evidence:** ✅ Observed in Admin dashboard (1:1413)

---

## 3. Razor Layouts

### 3.1 Layout Hierarchy

```
_Layout.cshtml (root layout, rarely used directly)
  ├─ _PublicLayout.cshtml (public pages: Landing, About, Pricing)
  ├─ _AuthLayout.cshtml (authentication flows: Sign In, Sign Up, Reset)
  └─ _WorkspaceLayout.cshtml (authenticated workspaces)
       ├─ Student views (no Area)
       ├─ Areas/Instructor/Views/_ViewStart.cshtml → Instructor layout
       └─ Areas/Admin/Views/_ViewStart.cshtml → Admin layout
```

### 3.2 `_Layout.cshtml` (Root)

**Location:** `Views/Shared/_Layout.cshtml`

**Purpose:** Base template with `<head>`, `<body>`, scripts, and common structure.

**Contents:**
- `<!DOCTYPE html>` and `<html lang="en">`
- `<head>`: viewport meta, title, Bootstrap CSS, custom CSS, Font Awesome, Google Fonts (Inter)
- `<body>`: `@RenderBody()`, Bootstrap JS, custom JS
- No navigation or content — child layouts define structure

**Example:**
```razor
<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="utf-8" />
    <meta name="viewport" content="width=device-width, initial-scale=1.0" />
    <title>@ViewData["Title"] - EduHub</title>
    <link rel="stylesheet" href="~/lib/bootstrap/dist/css/bootstrap.min.css" />
    <link rel="stylesheet" href="~/css/eduhub-custom.css" asp-append-version="true" />
    <link rel="stylesheet" href="https://cdnjs.cloudflare.com/ajax/libs/font-awesome/6.5.0/css/all.min.css" />
    <link rel="preconnect" href="https://fonts.googleapis.com">
    <link href="https://fonts.googleapis.com/css2?family=Inter:wght@400;600;700&display=swap" rel="stylesheet">
    @await RenderSectionAsync("Styles", required: false)
</head>
<body>
    @RenderBody()
    
    <script src="~/lib/jquery/dist/jquery.min.js"></script>
    <script src="~/lib/bootstrap/dist/js/bootstrap.bundle.min.js"></script>
    <script src="~/js/site.js" asp-append-version="true"></script>
    @await RenderSectionAsync("Scripts", required: false)
</body>
</html>
```

### 3.3 `_PublicLayout.cshtml`

**Location:** `Views/Shared/_PublicLayout.cshtml`

**Purpose:** Public-facing pages (Landing, About, Pricing, Course Directory, Course Detail).

**Structure:**
```razor
@{
    Layout = "_Layout";
}

<header>
    @await Html.PartialAsync("_PublicHeader")
</header>

<main>
    @RenderBody()
</main>

<footer>
    @await Html.PartialAsync("_Footer")
</footer>
```

**Used By:** Landing page, About, Pricing, Course directory, Course detail (for guest/non-enrolled), Public certificate verification

**Responsive:** Public header collapses to hamburger menu on mobile

**Figma Evidence:** ✅ Observed in Landing (1:6387), About (1:7116), Pricing (1:2470)

### 3.4 `_AuthLayout.cshtml`

**Location:** `Views/Shared/_AuthLayout.cshtml`

**Purpose:** Authentication flows (Sign In, Sign Up, Email Verification, Password Recovery, Reset Password, Onboarding).

**Structure:**
```razor
@{
    Layout = "_Layout";
}

<div class="auth-page d-flex min-vh-100">
    <div class="row g-0 w-100">
        <!-- Brand panel (desktop/tablet only) -->
        <div class="col-lg-6 d-none d-lg-flex auth-brand-panel">
            <div class="d-flex flex-column justify-content-center h-100 p-5">
                <img src="~/images/logo-white.svg" alt="EduHub" class="mb-4" style="max-width: 200px;">
                <h2 class="text-white mb-3">Learn at your own pace</h2>
                <p class="text-white-50 mb-4">Join thousands of students mastering new skills with expert instructors.</p>
                <img src="~/images/dashboard-preview.png" alt="" class="img-fluid rounded shadow-lg">
            </div>
        </div>
        
        <!-- Auth form panel -->
        <div class="col-lg-6 d-flex align-items-center justify-content-center p-4">
            <div class="auth-card w-100" style="max-width: 440px;">
                @RenderBody()
            </div>
        </div>
    </div>
</div>
```

**Used By:** Sign In (AU-01), Create Account (AU-04), Email Verification (AU-07), Verified & Onboarding (AU-10), Password Recovery (AU-13), Reset Password (AU-16)

**Responsive:**
- Desktop (≥992px): Two-column layout (brand panel + form)
- Mobile (<992px): Form only, full-width

**Figma Evidence:** ✅ Observed in all authentication screens (6:2, 1:988, 1:610, 1:546, 1:767, 1:674)

### 3.5 `_WorkspaceLayout.cshtml`

**Location:** `Views/Shared/_WorkspaceLayout.cshtml`

**Purpose:** Authenticated workspace for Student, Instructor, Admin.

**Structure:**
```razor
@{
    Layout = "_Layout";
}

<div class="workspace d-flex">
    <!-- Sidebar (desktop only) -->
    <aside class="workspace-sidebar d-none d-lg-flex flex-column">
        @await Component.InvokeAsync("WorkspaceSidebar", new { role = User.GetPrimaryRole() })
    </aside>
    
    <!-- Mobile/Tablet top bar -->
    <div class="workspace-mobile-header d-lg-none navbar navbar-light bg-white border-bottom">
        <button class="navbar-toggler" type="button" data-bs-toggle="offcanvas" data-bs-target="#workspaceSidebar">
            <span class="navbar-toggler-icon"></span>
        </button>
        <a class="navbar-brand mx-auto" href="#">EduHub</a>
        <a href="/student/profile" class="btn btn-link">
            <i class="bi bi-person-circle fs-4"></i>
        </a>
    </div>
    
    <!-- Offcanvas sidebar (mobile/tablet) -->
    <div class="offcanvas offcanvas-start d-lg-none" tabindex="-1" id="workspaceSidebar">
        <div class="offcanvas-header">
            <h5 class="offcanvas-title">Navigation</h5>
            <button type="button" class="btn-close" data-bs-dismiss="offcanvas"></button>
        </div>
        <div class="offcanvas-body p-0">
            @await Component.InvokeAsync("WorkspaceSidebar", new { role = User.GetPrimaryRole() })
        </div>
    </div>
    
    <!-- Main content area -->
    <main class="workspace-content flex-grow-1">
        @if (IsSectionDefined("PageHeading"))
        {
            <div class="workspace-header border-bottom bg-white p-4">
                @RenderSection("PageHeading", required: false)
            </div>
        }
        
        <div class="workspace-body p-4">
            @RenderBody()
        </div>
    </main>
</div>
```

**Used By:** Student dashboard and all student views, Instructor Area views, Admin Area views

**Responsive:**
- Desktop (≥992px): Fixed sidebar (240px) + content area
- Tablet/Mobile (<992px): Offcanvas drawer + full-width content

**Figma Evidence:** ✅ Observed in Student dashboard (1:306), Admin dashboard (1:1413)

---

## 4. MVC Areas

### 4.1 Area Structure

```
EduHub.Web/
  Controllers/           (default, public + student)
    HomeController.cs
    CoursesController.cs
    StudentController.cs
    AccountController.cs
  Areas/
    Instructor/
      Controllers/
        DashboardController.cs
        CoursesController.cs
        CourseBuilderController.cs
        AnalyticsController.cs
        QAController.cs
        AnnouncementsController.cs
      Views/
        Shared/
          _WorkspaceSidebar.cshtml (Instructor variant)
        Dashboard/
          Index.cshtml
        Courses/
          Index.cshtml
          Create.cshtml
          Edit.cshtml
        CourseBuilder/
          Edit.cshtml
    Admin/
      Controllers/
        DashboardController.cs
        UsersController.cs
        CourseApprovalController.cs
        CategoriesController.cs
        ReportsController.cs
        SettingsController.cs
      Views/
        Shared/
          _WorkspaceSidebar.cshtml (Admin variant)
        Dashboard/
          Index.cshtml
        Users/
          Index.cshtml
        CourseApproval/
          Index.cshtml
```

### 4.2 Area Registration

**Program.cs:**
```csharp
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");
```

### 4.3 Area Controllers

**Instructor Area:**
```csharp
namespace EduHub.Web.Areas.Instructor.Controllers;

[Area("Instructor")]
[Authorize(Roles = "Instructor")]
public class DashboardController : Controller
{
    private readonly ICourseService _courseService;
    
    public DashboardController(ICourseService courseService)
    {
        _courseService = courseService;
    }
    
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var userId = User.GetUserId();
        var dto = await _courseService.GetInstructorDashboardAsync(userId, ct);
        var vm = new InstructorDashboardViewModel
        {
            TotalCourses = dto.TotalCourses,
            TotalStudents = dto.TotalStudents,
            TotalEarnings = dto.TotalEarnings,
            RecentCourses = dto.RecentCourses.Select(MapToCourseCard).ToList()
        };
        return View(vm);
    }
}
```

**Admin Area:**
```csharp
namespace EduHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin")]
public class CourseApprovalController : Controller
{
    private readonly IAdminService _adminService;
    
    public CourseApprovalController(IAdminService adminService)
    {
        _adminService = adminService;
    }
    
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var dto = await _adminService.GetPendingCoursesAsync(ct);
        var vm = new CourseApprovalViewModel
        {
            PendingCourses = dto.Courses.Select(MapToApprovalCard).ToList()
        };
        return View(vm);
    }
    
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, CancellationToken ct)
    {
        await _adminService.ApproveAsCourseAsync(id, User.GetUserId(), ct);
        TempData["Success"] = "Course approved successfully.";
        return RedirectToAction(nameof(Index));
    }
}
```

---

## 5. Reusable Partial Views

### 5.1 Partial View Naming Convention

**Pattern:** `_ComponentName.cshtml`

**Location:** `Views/Shared/`

**Usage:**
```razor
@await Html.PartialAsync("_CourseCard", courseViewModel)
```

### 5.2 Core Partial Views

| Partial View | Purpose | Model | Figma |
|--------------|---------|-------|-------|
| `_PublicHeader.cshtml` | Public navigation | `PublicHeaderViewModel?` | ✅ 1:6387 |
| `_Footer.cshtml` | Site footer | `FooterViewModel?` | ✅ Inferred |
| `_PageHeading.cshtml` | Page title section | `PageHeadingViewModel` | ✅ Observed |
| `_CourseCard.cshtml` | Course card | `CourseCardViewModel` | ✅ 1:2 |
| `_CertificatePreviewCard.cshtml` | Certificate preview | `CertificatePreviewViewModel` | ✅ 1:4719 |
| `_DashboardWidget.cshtml` | Dashboard stat widget | `DashboardWidgetViewModel` | ✅ Inferred |
| `_ProgressBar.cshtml` | Progress indicator | `ProgressBarViewModel` | ✅ Observed |
| `_StarRating.cshtml` | Star rating display | `double rating` | ✅ Observed |
| `_Pagination.cshtml` | Pagination controls | `PaginationViewModel` | ✅ 1:2162 |
| `_LoadingSpinner.cshtml` | Loading indicator | None | ❌ Proposed |
| `_Toast.cshtml` | Toast notification | `ToastViewModel` | ❌ Proposed |
| `_Modal.cshtml` | Modal dialog template | `ModalViewModel` | ❌ Proposed |

### 5.3 Example: `_CourseCard.cshtml`

**Location:** `Views/Shared/_CourseCard.cshtml`

**Model:** `CourseCardViewModel`

```razor
@model CourseCardViewModel

<div class="card course-card h-100">
    <a href="@Url.Action("Details", "Courses", new { id = Model.Id })" class="text-decoration-none">
        <img src="@Model.ThumbnailUrl" class="card-img-top" alt="@Model.Title" loading="lazy">
    </a>
    <div class="card-body d-flex flex-column">
        <h5 class="card-title text-truncate-2">
            <a href="@Url.Action("Details", "Courses", new { id = Model.Id })" class="text-decoration-none text-dark">
                @Model.Title
            </a>
        </h5>
        <p class="card-text small text-muted mb-2">@Model.InstructorName</p>
        
        <div class="d-flex align-items-center mb-2">
            @await Html.PartialAsync("_StarRating", Model.Rating)
            <span class="ms-2 small text-muted">(@Model.ReviewCount)</span>
        </div>
        
        <div class="mt-auto">
            @if (Model.IsEnrolled)
            {
                <div class="progress mb-2" style="height: 6px;">
                    <div class="progress-bar" role="progressbar" 
                         style="width: @Model.ProgressPercent%;" 
                         aria-valuenow="@Model.ProgressPercent" 
                         aria-valuemin="0" 
                         aria-valuemax="100"></div>
                </div>
                <span class="small text-muted">@Model.ProgressPercent% complete</span>
            }
            else
            {
                <div class="d-flex justify-content-between align-items-center">
                    <span class="fw-bold text-primary fs-5">$@Model.Price.ToString("0.00")</span>
                </div>
            }
        </div>
    </div>
</div>
```

### 5.4 Example: `_PageHeading.cshtml`

**Location:** `Views/Shared/_PageHeading.cshtml`

**Model:** `PageHeadingViewModel`

```razor
@model PageHeadingViewModel

<div class="page-heading">
    <div class="d-flex justify-content-between align-items-center">
        <div>
            <h1 class="mb-1">@Model.Title</h1>
            @if (!string.IsNullOrEmpty(Model.Subtitle))
            {
                <p class="text-muted mb-0">@Model.Subtitle</p>
            }
        </div>
        @if (Model.Actions != null && Model.Actions.Any())
        {
            <div class="d-flex gap-2">
                @foreach (var action in Model.Actions)
                {
                    <a href="@action.Url" class="btn btn-@action.Style">
                        @if (!string.IsNullOrEmpty(action.Icon))
                        {
                            <i class="@action.Icon me-2"></i>
                        }
                        @action.Label
                    </a>
                }
            </div>
        }
    </div>
</div>
```

---

## 6. ViewComponents

### 6.1 ViewComponent Strategy

**Use ViewComponents when:**
- Component requires business logic or service calls
- Component has complex model construction
- Component is reused across multiple views with varying data sources

**Use Partial Views when:**
- Component is purely presentational
- Model is passed directly from controller
- No additional data fetching needed

### 6.2 Core ViewComponents

| ViewComponent | Purpose | Invocation | Figma |
|---------------|---------|------------|-------|
| `WorkspaceSidebarViewComponent` | Role-based sidebar navigation | `@await Component.InvokeAsync("WorkspaceSidebar")` | ✅ 1:3, 1:307 |
| `CourseCurriculumViewComponent` | Course player curriculum | `@await Component.InvokeAsync("CourseCurriculum", new { courseId = Model.Id })` | ✅ 33:2 |
| `EnrollmentStepsViewComponent` | Enrollment progress indicator | `@await Component.InvokeAsync("EnrollmentSteps", new { currentStep = 2 })` | ✅ 1:3804 |
| `FilterPanelViewComponent` | Course filter sidebar | `@await Component.InvokeAsync("FilterPanel")` | ❌ Proposed |
| `NotificationsViewComponent` | User notifications dropdown | `@await Component.InvokeAsync("Notifications")` | ❌ Proposed |

### 6.3 Example: `WorkspaceSidebarViewComponent`

**Location:** `ViewComponents/WorkspaceSidebarViewComponent.cs`

```csharp
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.ViewComponents;

public class WorkspaceSidebarViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(string? role = null)
    {
        // Determine role from parameter or current user
        role ??= UserClaimsPrincipal?.GetPrimaryRole();
        
        var vm = new WorkspaceSidebarViewModel
        {
            Role = role,
            Items = GetNavigationItems(role),
            UserName = UserClaimsPrincipal?.Identity?.Name,
            UserEmail = UserClaimsPrincipal?.FindFirst(ClaimTypes.Email)?.Value
        };
        
        return View(vm);
    }
    
    private List<NavItem> GetNavigationItems(string role)
    {
        return role switch
        {
            "Student" => new List<NavItem>
            {
                new("Dashboard", "/student/dashboard", "bi-house-door"),
                new("My Courses", "/student/courses", "bi-book"),
                new("Grades", "/student/grades", "bi-clipboard-check"),
                new("Certificates", "/student/certificates", "bi-award"),
                new("Profile", "/student/profile", "bi-person")
            },
            "Instructor" => new List<NavItem>
            {
                new("Dashboard", "/instructor/dashboard", "bi-house-door"),
                new("My Courses", "/instructor/courses", "bi-book"),
                new("Course Builder", "/instructor/courses/create", "bi-plus-circle"),
                new("Analytics", "/instructor/analytics", "bi-graph-up"),
                new("Q&A", "/instructor/qa", "bi-chat-dots"),
                new("Profile", "/instructor/profile", "bi-person")
            },
            "Admin" => new List<NavItem>
            {
                new("Dashboard", "/admin/dashboard", "bi-house-door"),
                new("Users", "/admin/users", "bi-people"),
                new("Course Approval", "/admin/courses/pending", "bi-check-circle"),
                new("Categories", "/admin/categories", "bi-tags"),
                new("Reports", "/admin/reports", "bi-file-bar-graph"),
                new("Settings", "/admin/settings", "bi-gear")
            },
            _ => new List<NavItem>()
        };
    }
}

public record NavItem(string Label, string Url, string Icon);
```

**View:** `Views/Shared/Components/WorkspaceSidebar/Default.cshtml`

```razor
@model WorkspaceSidebarViewModel

<div class="sidebar-header p-3 border-bottom">
    <a href="/" class="navbar-brand">EduHub</a>
</div>

<nav class="sidebar-nav flex-grow-1">
    <ul class="nav flex-column">
        @foreach (var item in Model.Items)
        {
            var isActive = ViewContext.RouteData.Values["controller"]?.ToString() == item.Url.Split('/')[2];
            <li class="nav-item">
                <a class="nav-link @(isActive ? "active" : "")" 
                   href="@item.Url"
                   aria-current="@(isActive ? "page" : null)">
                    <i class="@item.Icon me-2"></i>
                    @item.Label
                </a>
            </li>
        }
    </ul>
</nav>

<div class="sidebar-footer p-3 border-top">
    <div class="d-flex align-items-center mb-2">
        <div class="flex-grow-1">
            <div class="small fw-semibold">@Model.UserName</div>
            <div class="text-muted" style="font-size: 0.75rem;">@Model.UserEmail</div>
        </div>
    </div>
    <form asp-action="Logout" asp-controller="Account" method="post" class="w-100">
        @Html.AntiForgeryToken()
        <button type="submit" class="btn btn-outline-secondary w-100">
            <i class="bi bi-box-arrow-right me-2"></i>Sign Out
        </button>
    </form>
</div>
```

---

## 7. CSS Architecture

### 7.1 File Structure

```
wwwroot/css/
  bootstrap.min.css         (CDN fallback)
  eduhub-variables.css      (Design tokens as CSS custom properties)
  eduhub-base.css           (Base styles, resets, typography)
  eduhub-components.css     (Component-specific styles)
  eduhub-utilities.css      (Custom utility classes)
  eduhub-layouts.css        (Layout-specific styles)
  eduhub-responsive.css     (Responsive overrides)
  site.css                  (Legacy, refactor into above files)
```

### 7.2 `eduhub-variables.css` (Design Tokens)

**Purpose:** CSS custom properties for theming and consistency.

```css
:root {
  /* Brand Colors */
  --color-primary: #5B50E8;
  --color-primary-dark: #4A3FD6;
  --color-primary-light: #7066F0;
  --color-white: #FFFFFF;
  --color-black: #1A1A1A;
  
  /* Semantic Colors (TBD: extract from Figma) */
  --color-success: #28A745;
  --color-warning: #FFC107;
  --color-error: #DC3545;
  --color-info: #17A2B8;
  
  /* Neutral Grays */
  --color-gray-100: #F8F9FA;
  --color-gray-200: #E9ECEF;
  --color-gray-300: #DEE2E6;
  --color-gray-400: #CED4DA;
  --color-gray-500: #ADB5BD;
  --color-gray-600: #6C757D;
  --color-gray-700: #495057;
  --color-gray-800: #343A40;
  --color-gray-900: #212529;
  
  /* Typography */
  --font-family-primary: 'Inter', sans-serif;
  --font-size-base: 1rem;
  --font-weight-regular: 400;
  --font-weight-semibold: 600;
  --font-weight-bold: 700;
  
  /* Spacing Scale */
  --spacing-xs: 0.25rem;   /* 4px */
  --spacing-sm: 0.5rem;    /* 8px */
  --spacing-md: 1rem;      /* 16px */
  --spacing-lg: 1.5rem;    /* 24px */
  --spacing-xl: 2rem;      /* 32px */
  --spacing-2xl: 3rem;     /* 48px */
  
  /* Border Radius */
  --radius-sm: 4px;
  --radius-md: 8px;
  --radius-lg: 12px;
  --radius-full: 9999px;
  
  /* Shadows */
  --shadow-sm: 0 1px 2px rgba(0, 0, 0, 0.05);
  --shadow-md: 0 4px 6px rgba(0, 0, 0, 0.1);
  --shadow-lg: 0 10px 15px rgba(0, 0, 0, 0.15);
  --shadow-xl: 0 20px 25px rgba(0, 0, 0, 0.2);
  
  /* Button Tokens */
  --btn-primary-bg: var(--color-primary);
  --btn-primary-text: var(--color-white);
  --btn-primary-bg-hover: var(--color-primary-dark);
  --btn-font-size: 13px;
  --btn-font-weight: var(--font-weight-semibold);
  --btn-padding-x: 18px;
  --btn-padding-y: 10px;
  --btn-border-radius: var(--radius-md);
  
  /* Layout */
  --sidebar-width: 240px;
  --header-height: 64px;
  --container-max-width: 1320px;
  
  /* Z-index Scale */
  --z-dropdown: 1000;
  --z-sticky: 1020;
  --z-fixed: 1030;
  --z-modal-backdrop: 1040;
  --z-modal: 1050;
  --z-toast: 1060;
}
```

### 7.3 `eduhub-base.css`

**Purpose:** Base styles, resets, and typography.

```css
/* Base Typography */
body {
  font-family: var(--font-family-primary);
  font-size: var(--font-size-base);
  color: var(--color-gray-900);
  line-height: 1.5;
}

h1, h2, h3, h4, h5, h6 {
  font-weight: var(--font-weight-semibold);
  line-height: 1.2;
  margin-bottom: var(--spacing-md);
}

h1 { font-size: 2rem; }
h2 { font-size: 1.5rem; }
h3 { font-size: 1.25rem; }
h4 { font-size: 1.125rem; }

a {
  color: var(--color-primary);
  text-decoration: none;
  transition: color 0.2s;
}

a:hover {
  color: var(--color-primary-dark);
}

/* Focus Visible */
:focus-visible {
  outline: 2px solid var(--color-primary);
  outline-offset: 2px;
}

button:focus:not(:focus-visible),
a:focus:not(:focus-visible) {
  outline: none;
}

/* Text Utilities */
.text-truncate-2 {
  display: -webkit-box;
  -webkit-box-orient: vertical;
  -webkit-line-clamp: 2;
  overflow: hidden;
  line-height: 1.4;
  max-height: calc(1.4em * 2);
}
```

### 7.4 `eduhub-components.css`

**Purpose:** Component-specific styles.

```css
/* Button Overrides */
.btn-primary {
  background-color: var(--btn-primary-bg);
  border-color: var(--btn-primary-bg);
  color: var(--btn-primary-text);
  font-size: var(--btn-font-size);
  font-weight: var(--btn-font-weight);
  padding: var(--btn-padding-y) var(--btn-padding-x);
  border-radius: var(--btn-border-radius);
  transition: all 0.2s;
}

.btn-primary:hover {
  background-color: var(--btn-primary-bg-hover);
  border-color: var(--btn-primary-bg-hover);
}

/* Course Card */
.course-card {
  transition: box-shadow 0.2s, transform 0.2s;
  border-radius: var(--radius-md);
  overflow: hidden;
  border: 1px solid var(--color-gray-300);
}

.course-card:hover {
  box-shadow: var(--shadow-lg);
  transform: translateY(-2px);
}

.course-card .card-img-top {
  aspect-ratio: 16 / 9;
  object-fit: cover;
}

/* Sidebar */
.workspace-sidebar {
  width: var(--sidebar-width);
  height: 100vh;
  position: fixed;
  top: 0;
  left: 0;
  background: var(--color-gray-100);
  border-right: 1px solid var(--color-gray-300);
  z-index: var(--z-fixed);
  display: flex;
  flex-direction: column;
}

.sidebar-nav .nav-link {
  padding: 0.75rem 1rem;
  color: var(--color-gray-700);
  border-left: 3px solid transparent;
  transition: all 0.2s;
}

.sidebar-nav .nav-link:hover {
  background: rgba(0, 0, 0, 0.05);
  color: var(--color-gray-900);
}

.sidebar-nav .nav-link.active {
  color: var(--color-primary);
  background: rgba(91, 80, 232, 0.1);
  border-left-color: var(--color-primary);
  font-weight: var(--font-weight-semibold);
}

/* Workspace Content */
@media (min-width: 992px) {
  .workspace-content {
    margin-left: var(--sidebar-width);
  }
}

.workspace-header {
  background: var(--color-white);
  border-bottom: 1px solid var(--color-gray-300);
  padding: var(--spacing-lg);
}

.workspace-body {
  padding: var(--spacing-lg);
  min-height: calc(100vh - 80px);
}

/* Dashboard Widgets */
.dashboard-widget {
  border: 1px solid var(--color-gray-300);
  border-radius: var(--radius-md);
  transition: box-shadow 0.2s;
}

.dashboard-widget:hover {
  box-shadow: var(--shadow-md);
}

/* Progress Bar */
.progress {
  background-color: var(--color-gray-200);
  border-radius: var(--radius-sm);
}

.progress-bar {
  background-color: var(--color-primary);
  transition: width 0.4s ease;
}

/* Auth Layout */
.auth-brand-panel {
  background: linear-gradient(135deg, var(--color-primary) 0%, var(--color-primary-dark) 100%);
  color: var(--color-white);
}

.auth-card {
  padding: var(--spacing-2xl);
  background: var(--color-white);
  border-radius: var(--radius-md);
  box-shadow: var(--shadow-md);
}
```

### 7.5 `eduhub-responsive.css`

**Purpose:** Mobile-specific overrides and responsive adjustments.

```css
/* Touch Target Enforcement */
@media (max-width: 767px) {
  .btn,
  .form-control,
  .form-select,
  .nav-link {
    min-height: 44px;
  }
  
  .form-control,
  .form-select {
    font-size: 16px; /* Prevent iOS zoom */
  }
  
  /* Workspace adjustments */
  .workspace-body {
    padding: var(--spacing-md);
  }
  
  /* Reduce spacing on mobile */
  .page-heading h1 {
    font-size: 1.5rem;
  }
  
  /* Course card adjustments */
  .course-card {
    margin-bottom: var(--spacing-md);
  }
  
  /* Mobile table cards */
  .mobile-card-list .card {
    border-radius: var(--radius-md);
    box-shadow: var(--shadow-sm);
    margin-bottom: var(--spacing-sm);
  }
}

/* Tablet adjustments */
@media (min-width: 768px) and (max-width: 991px) {
  .workspace-content {
    margin-left: 0;
  }
}
```

---

## 8. JavaScript Organization

### 8.1 File Structure

```
wwwroot/js/
  bootstrap.bundle.min.js   (CDN fallback)
  jquery.min.js             (Legacy support, phase out)
  site.js                   (Global initialization)
  modules/
    video-player.js         (Video.js initialization, FR-LRN-01)
    form-validation.js      (Client-side validation)
    course-builder.js       (Drag-and-drop curriculum, FR-BLD-01)
    quiz-player.js          (Quiz interaction, FR-QUIZ-02-05)
    chart-init.js           (Chart.js dashboards, FR-ANL-06)
    toast-notifications.js  (Toast management)
    progress-tracker.js     (Lesson progress, FR-LRN-02)
```

### 8.2 `site.js` (Global Initialization)

```javascript
// Global site initialization
(function() {
    'use strict';

    // Initialize Bootstrap tooltips
    var tooltipTriggerList = [].slice.call(document.querySelectorAll('[data-bs-toggle="tooltip"]'));
    tooltipTriggerList.forEach(function (tooltipTriggerEl) {
        new bootstrap.Tooltip(tooltipTriggerEl);
    });

    // Initialize Bootstrap toasts
    var toastElList = [].slice.call(document.querySelectorAll('.toast'));
    toastElList.forEach(function (toastEl) {
        var toast = new bootstrap.Toast(toastEl, { autohide: true, delay: 5000 });
        toast.show();
    });

    // Form validation
    var forms = document.querySelectorAll('.needs-validation');
    Array.prototype.slice.call(forms).forEach(function (form) {
        form.addEventListener('submit', function (event) {
            if (!form.checkValidity()) {
                event.preventDefault();
                event.stopPropagation();
            }
            form.classList.add('was-validated');
        }, false);
    });

    // Mobile sidebar auto-close after navigation
    var offcanvasElements = document.querySelectorAll('.offcanvas');
    offcanvasElements.forEach(function(el) {
        el.addEventListener('click', function(e) {
            if (e.target.classList.contains('nav-link')) {
                var offcanvas = bootstrap.Offcanvas.getInstance(el);
                if (offcanvas) {
                    offcanvas.hide();
                }
            }
        });
    });
})();
```

### 8.3 `modules/video-player.js` (Video.js)

**Purpose:** Initialize Video.js player with EduHub configuration (FR-LRN-01, FR-VID-04).

```javascript
// Video.js player initialization
(function() {
    'use strict';

    if (typeof videojs === 'undefined') {
        console.warn('Video.js not loaded');
        return;
    }

    const initVideoPlayer = function() {
        const videoElement = document.getElementById('course-video-player');
        if (!videoElement) return;

        const player = videojs('course-video-player', {
            responsive: true,
            fluid: true,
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
                    'playbackRateMenuButton',
                    'fullscreenToggle'
                ]
            }
        });

        // Progress tracking (FR-LRN-02)
        let progressInterval;
        player.on('play', function() {
            progressInterval = setInterval(function() {
                const lessonId = videoElement.dataset.lessonId;
                const currentTime = player.currentTime();
                const duration = player.duration();
                const progress = (currentTime / duration) * 100;

                // Send progress update to server
                if (progress > 0 && progress % 10 < 1) { // Every 10%
                    updateLessonProgress(lessonId, currentTime, progress);
                }
            }, 5000);
        });

        player.on('pause', function() {
            clearInterval(progressInterval);
        });

        player.on('ended', function() {
            clearInterval(progressInterval);
            const lessonId = videoElement.dataset.lessonId;
            markLessonComplete(lessonId);
        });

        // Resume from last position (FR-LRN-07)
        const savedTime = videoElement.dataset.resumeTime;
        if (savedTime && savedTime > 0) {
            player.currentTime(parseFloat(savedTime));
        }
    };

    const updateLessonProgress = function(lessonId, currentTime, progress) {
        fetch(`/api/progress/update`, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': document.querySelector('input[name="__RequestVerificationToken"]').value
            },
            body: JSON.stringify({ lessonId, currentTime, progress })
        });
    };

    const markLessonComplete = function(lessonId) {
        fetch(`/api/progress/complete`, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': document.querySelector('input[name="__RequestVerificationToken"]').value
            },
            body: JSON.stringify({ lessonId })
        }).then(response => {
            if (response.ok) {
                // Show completion toast
                showToast('Lesson completed!', 'success');
            }
        });
    };

    // Initialize on page load
    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initVideoPlayer);
    } else {
        initVideoPlayer();
    }
})();
```

### 8.4 `modules/chart-init.js` (Chart.js)

**Purpose:** Initialize Chart.js dashboards (FR-ANL-06).

```javascript
// Chart.js initialization
(function() {
    'use strict';

    if (typeof Chart === 'undefined') {
        console.warn('Chart.js not loaded');
        return;
    }

    // Responsive chart options
    const getChartOptions = function(type) {
        const isMobile = window.innerWidth < 768;
        
        return {
            responsive: true,
            maintainAspectRatio: true,
            aspectRatio: isMobile ? 1.5 : 2,
            plugins: {
                legend: {
                    position: isMobile ? 'bottom' : 'top',
                    labels: {
                        padding: isMobile ? 10 : 15,
                        font: {
                            size: isMobile ? 11 : 12
                        }
                    }
                },
                tooltip: {
                    mode: 'index',
                    intersect: false,
                    padding: isMobile ? 8 : 12
                }
            },
            scales: type !== 'pie' && type !== 'doughnut' ? {
                x: {
                    ticks: {
                        maxRotation: isMobile ? 45 : 0,
                        font: {
                            size: isMobile ? 10 : 11
                        }
                    }
                }
            } : {}
        };
    };

    // Initialize all charts on page
    const initCharts = function() {
        const chartElements = document.querySelectorAll('canvas[data-chart]');
        
        chartElements.forEach(function(canvas) {
            const type = canvas.dataset.chartType || 'line';
            const dataUrl = canvas.dataset.chartData;
            
            if (!dataUrl) {
                console.warn('No data URL for chart', canvas.id);
                return;
            }
            
            fetch(dataUrl)
                .then(response => response.json())
                .then(data => {
                    new Chart(canvas, {
                        type: type,
                        data: data,
                        options: getChartOptions(type)
                    });
                })
                .catch(error => console.error('Error loading chart data:', error));
        });
    };

    // Initialize on page load
    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initCharts);
    } else {
        initCharts();
    }
})();
```

---

## 9. Bootstrap 5 Utilities

### 9.1 Core Utility Classes

**Display:**
```html
<!-- Hide on mobile, show on desktop -->
<div class="d-none d-md-block">Desktop only</div>

<!-- Show on mobile, hide on desktop -->
<div class="d-block d-md-none">Mobile only</div>
```

**Flexbox:**
```html
<!-- Stack on mobile, row on desktop -->
<div class="d-flex flex-column flex-md-row">
  <div>Item 1</div>
  <div>Item 2</div>
</div>
```

**Spacing:**
```html
<!-- Responsive padding -->
<div class="p-3 p-md-4 p-lg-5">Content</div>

<!-- Responsive margin -->
<div class="mb-3 mb-md-0 me-md-3">Content</div>
```

**Typography:**
```html
<!-- Responsive text size -->
<p class="fs-6 fs-md-5 fs-lg-4">Text</p>

<!-- Responsive alignment -->
<h1 class="text-center text-md-start">Heading</h1>
```

### 9.2 Custom Utility Classes

Add to `eduhub-utilities.css`:

```css
/* Aspect Ratios */
.aspect-16-9 {
  aspect-ratio: 16 / 9;
}

.aspect-4-3 {
  aspect-ratio: 4 / 3;
}

.aspect-1-1 {
  aspect-ratio: 1 / 1;
}

/* Text Utilities */
.text-truncate-2 {
  display: -webkit-box;
  -webkit-box-orient: vertical;
  -webkit-line-clamp: 2;
  overflow: hidden;
}

.text-truncate-3 {
  display: -webkit-box;
  -webkit-box-orient: vertical;
  -webkit-line-clamp: 3;
  overflow: hidden;
}

/* Touch Targets */
.touch-target {
  min-height: 44px;
  min-width: 44px;
}

/* Shadows */
.shadow-sm-hover:hover {
  box-shadow: var(--shadow-sm);
}

.shadow-md-hover:hover {
  box-shadow: var(--shadow-md);
}

/* Loading States */
.loading-skeleton {
  background: linear-gradient(90deg, var(--color-gray-200) 25%, var(--color-gray-300) 50%, var(--color-gray-200) 75%);
  background-size: 200% 100%;
  animation: loading 1.5s infinite;
}

@keyframes loading {
  0% { background-position: 200% 0; }
  100% { background-position: -200% 0; }
}
```

---

## 10. Design Token Integration

### 10.1 Token Extraction Status

**Completed:**
- ✅ Primary button tokens (observed from Figma node 1:6407)
- ✅ Primary color `#5B50E8`

**Pending:**
- ⏳ Full color palette (success, warning, error, neutrals)
- ⏳ Typography scale (headings, body, captions)
- ⏳ Spacing scale (margins, padding)
- ⏳ Shadow/elevation tokens

### 10.2 Bootstrap Theme Override

**File:** `eduhub-variables.css`

**Bootstrap Integration:**
```css
:root {
  /* Override Bootstrap defaults */
  --bs-primary: #5B50E8;
  --bs-primary-rgb: 91, 80, 232;
  
  --bs-body-font-family: 'Inter', sans-serif;
  --bs-body-font-size: 1rem;
  --bs-body-font-weight: 400;
  --bs-body-line-height: 1.5;
  --bs-body-color: #212529;
  
  --bs-link-color: #5B50E8;
  --bs-link-hover-color: #4A3FD6;
  
  --bs-border-radius: 8px;
  --bs-border-radius-sm: 4px;
  --bs-border-radius-lg: 12px;
  
  --bs-btn-font-size: 13px;
  --bs-btn-font-weight: 600;
  --bs-btn-padding-x: 18px;
  --bs-btn-padding-y: 10px;
}
```

### 10.3 Token Usage in Components

**Example: Button Component**
```css
.btn-primary {
  background-color: var(--btn-primary-bg);
  color: var(--btn-primary-text);
  font-size: var(--btn-font-size);
  font-weight: var(--btn-font-weight);
  padding: var(--btn-padding-y) var(--btn-padding-x);
  border-radius: var(--btn-border-radius);
}

.btn-primary:hover {
  background-color: var(--btn-primary-bg-hover);
}
```

**Example: Card Component**
```css
.course-card {
  border-radius: var(--radius-md);
  box-shadow: var(--shadow-sm);
  transition: box-shadow 0.2s;
}

.course-card:hover {
  box-shadow: var(--shadow-md);
}
```

---

## 11. Feature Implementation Order

### 11.1 Phase 1: Foundation (Weeks 1-2)

**Goal:** Establish layouts, navigation, and authentication.

| Priority | Feature | Requirement | Figma | Deliverable |
|----------|---------|-------------|-------|-------------|
| 1 | Layouts and navigation | NFR-ARCH-01 | ✅ 1:6387, 1:3 | `_Layout.cshtml`, `_PublicLayout.cshtml`, `_AuthLayout.cshtml`, `_WorkspaceLayout.cshtml` |
| 2 | Public header and footer | — | ✅ 1:6387 | `_PublicHeader.cshtml`, `_Footer.cshtml` |
| 3 | Workspace sidebar (all roles) | FR-AUTH-01 | ✅ 1:3, 1:307 | `WorkspaceSidebarViewComponent` |
| 4 | Sign In / Sign Up | FR-AUTH-02, FR-AUTH-04 | ✅ AU-01, AU-04 | `AccountController`, authentication views |
| 5 | Password recovery and reset | FR-AUTH-04 | ✅ AU-13, AU-16 | Password reset views and flow |
| 6 | Email verification and onboarding | — | ✅ AU-07, AU-10 | Email verification views |
| 7 | Design tokens and CSS architecture | — | ✅ Partial | `eduhub-variables.css`, `eduhub-base.css`, `eduhub-components.css` |

**Acceptance Criteria:**
- [ ] All three layouts render correctly
- [ ] Navigation changes based on role (Guest, Student, Instructor, Admin)
- [ ] Authentication flow complete (register, login, logout, reset password)
- [ ] Responsive navigation works on mobile (offcanvas drawer)
- [ ] CSS variables defined and applied

### 11.2 Phase 2: Course Catalog and Browsing (Weeks 3-4)

**Goal:** Public course discovery and detail pages.

| Priority | Feature | Requirement | Figma | Deliverable |
|----------|---------|-------------|-------|-------------|
| 1 | Landing page | — | ✅ PW-02, PW-03, PW-04 | `HomeController`, `Index.cshtml` |
| 2 | Course directory (browse, filter, search) | FR-CAT-01-04 | ✅ PW-01 | `CoursesController.Index`, `_CourseCard.cshtml`, filter panel |
| 3 | Course detail page (public) | FR-CAT-07 | ✅ Inferred | `CoursesController.Details` |
| 4 | Category and subcategory navigation | FR-CAT-04 | ✅ Inferred | Category filter integration |
| 5 | Pagination and sorting | FR-CAT-08 | ✅ 1:2162 | `_Pagination.cshtml` |
| 6 | About and Pricing pages | — | ✅ PW-05, PW-08 | Static content pages |

**Acceptance Criteria:**
- [ ] Course directory displays published courses in grid
- [ ] Filtering by category, level, price, rating works
- [ ] Text search functional
- [ ] Course detail page shows curriculum outline, instructor, price, rating
- [ ] Responsive course cards (4 cols desktop, 2 tablet, 1 mobile)
- [ ] Pagination works with 12 courses per page

### 11.3 Phase 3: Student Learning Experience (Weeks 5-6)

**Goal:** Course player, progress tracking, notes, bookmarks.

| Priority | Feature | Requirement | Figma | Deliverable |
|----------|---------|-------------|-------|-------------|
| 1 | Student dashboard | — | ✅ SW-01 | `StudentController.Dashboard`, dashboard widgets |
| 2 | Enrolled courses list | FR-ENR-02 | ✅ Inferred | `StudentController.Courses` |
| 3 | Course player (video + curriculum) | FR-LRN-01, FR-LRN-10 | ✅ SW-05, SW-06, SW-07 | `CoursesController.Player`, `Video.js` integration |
| 4 | Curriculum sidebar | — | ✅ 33:2 | `CourseCurriculumViewComponent` |
| 5 | Progress tracking and progress bar | FR-LRN-02, FR-LRN-03 | ✅ Observed | `progress-tracker.js`, progress API |
| 6 | Notes and bookmarks | FR-LRN-04, FR-LRN-05 | ✅ Inferred | Notes UI in player tabs |
| 7 | Resume from last position | FR-LRN-07 | — | Resume logic in `video-player.js` |
| 8 | Q&A for students | FR-QA-02 | ✅ SW-08, SW-09 | Q&A views and posting |

**Acceptance Criteria:**
- [ ] Student can watch enrolled course videos
- [ ] Video.js player responsive and functional
- [ ] Progress tracked automatically (≥90% completion threshold)
- [ ] Progress bar visible on enrolled course cards
- [ ] Notes and bookmarks persist
- [ ] Resume from last watched position works
- [ ] Curriculum sidebar collapses on mobile

### 11.4 Phase 4: Enrollment and Payment (Weeks 7-8)

**Goal:** Shopping cart, Stripe checkout, enrollment confirmation.

| Priority | Feature | Requirement | Figma | Deliverable |
|----------|---------|-------------|-------|-------------|
| 1 | Shopping cart | FR-CART-01-03 | ✅ EP-01 | `CartController`, cart views |
| 2 | Enrollment flow (4 steps) | FR-ENR-01 | ✅ EP-01 to EP-12 | Enrollment step views with `EnrollmentStepsViewComponent` |
| 3 | Stripe payment integration | FR-PAY-01, FR-PAY-11 | ✅ EP-07 | `PaymentController`, Stripe.NET |
| 4 | Coupon code application | FR-PAY-02 | ✅ Inferred | Coupon input and validation |
| 5 | Order confirmation | — | ✅ EP-10 | Confirmation view |
| 6 | Purchase history | FR-PAY-06, FR-PAY-07 | — | Purchase history view |
| 7 | Free course enrollment | FR-PAY-05 | — | Free enrollment shortcut |

**Acceptance Criteria:**
- [ ] Cart persists across sessions
- [ ] Cart prevents duplicates and owned courses
- [ ] Enrollment flow shows 4 steps: Select → Personal Info → Payment → Confirmation
- [ ] Stripe payment processes successfully
- [ ] Coupon codes apply discounts correctly
- [ ] Free courses enroll immediately without payment
- [ ] Responsive enrollment flow (mobile-friendly)

### 11.5 Phase 5: Instructor Workspace (Weeks 9-10)

**Goal:** Course creation, course builder, video upload, analytics.

| Priority | Feature | Requirement | Figma | Deliverable |
|----------|---------|-------------|-------|-------------|
| 1 | Instructor dashboard | FR-COURSE-10 | ❌ Proposed | `InstructorController.Dashboard` (Instructor Area) |
| 2 | My Courses (instructor view) | FR-COURSE-01 | ❌ Proposed | `InstructorController.Courses` |
| 3 | Create / Edit course | FR-COURSE-01-04 | ❌ Proposed | Course create/edit forms |
| 4 | Course builder (drag-and-drop) | FR-BLD-01, FR-BLD-08 | ❌ Proposed | `CourseBuilderController`, `course-builder.js` |
| 5 | Video upload and processing status | FR-VID-01-03, FR-VID-05 | ❌ Proposed | Video upload UI with progress |
| 6 | Preview and publish | FR-BLD-02, FR-BLD-04 | ❌ Proposed | Preview mode, submit for approval |
| 7 | Instructor analytics | FR-COURSE-06, FR-ANL-01-04 | ❌ Proposed | Analytics views with Chart.js |
| 8 | Q&A management | FR-QA-01 | ❌ Proposed | Instructor Q&A response views |
| 9 | Announcements | FR-ANN-01 | ❌ Proposed | Announcement management views |

**Acceptance Criteria:**
- [ ] Instructor can create and edit courses
- [ ] Course builder allows drag-and-drop reordering of sections/lessons
- [ ] Video upload shows progress and processing status
- [ ] Instructor can preview course before submitting for approval
- [ ] Submit for approval button blocked until minimum content exists
- [ ] Analytics charts display enrollment, revenue, completion rates
- [ ] Instructor can respond to student Q&A
- [ ] Announcements visible to enrolled students

### 11.6 Phase 6: Quizzes and Certificates (Weeks 11-12)

**Goal:** Quiz system, certificate generation, certificate archive.

| Priority | Feature | Requirement | Figma | Deliverable |
|----------|---------|-------------|-------|-------------|
| 1 | Quiz creation (instructor) | FR-QUIZ-01-04, FR-QUIZ-06 | ❌ Proposed | Quiz builder views |
| 2 | Quiz player (student) | FR-QUIZ-05, FR-QUIZ-10 | ❌ Proposed | `quiz-player.js`, quiz views |
| 3 | Quiz results and explanations | FR-QUIZ-05 | ❌ Proposed | Results view with explanations |
| 4 | Certificate generation | FR-CERT-01-03, FR-CERT-06 | ✅ SW-14 | Certificate PDF generation (iText 7) |
| 5 | Certificate archive | FR-CERT-07 | ✅ SW-03 | `StudentController.Certificates` |
| 6 | Public certificate verification | FR-CERT-04 | ✅ PW-11 | Public verification page |
| 7 | LinkedIn share | FR-CERT-05 | ✅ Proposed | LinkedIn share button |

**Acceptance Criteria:**
- [ ] Instructor can create quizzes with multiple choice, true/false, fill-in-blank
- [ ] Student can take quiz and see results instantly
- [ ] Passing score enforced (minimum score threshold)
- [ ] Certificate generated automatically on course completion
- [ ] Certificate displays student name, course title, completion date, unique code
- [ ] Student can download certificate PDF
- [ ] Public verification page works without login
- [ ] LinkedIn share link functional

### 11.7 Phase 7: Reviews and Ratings (Week 13)

**Goal:** Course reviews, star ratings, helpful votes.

| Priority | Feature | Requirement | Figma | Deliverable |
|----------|---------|-------------|-------|-------------|
| 1 | Submit review | FR-REV-01, FR-REV-02 | ❌ Proposed | Review submission form |
| 2 | Display reviews | FR-REV-03, FR-REV-08 | ❌ Proposed | Reviews section on course detail page |
| 3 | Helpful votes | FR-REV-04 | ❌ Proposed | Helpful vote buttons |
| 4 | Edit/delete own review | FR-REV-06 | ❌ Proposed | Review edit/delete actions |

**Acceptance Criteria:**
- [ ] Enrolled student can submit review (1-5 stars + written review)
- [ ] One review per student per course
- [ ] Average rating and review count displayed on course cards and detail page
- [ ] Reviews sortable by most helpful
- [ ] Helpful vote system works (one vote per user per review)
- [ ] Student can edit or delete their own review

### 11.8 Phase 8: Admin Workspace (Week 14)

**Goal:** User management, course approval, platform settings.

| Priority | Feature | Requirement | Figma | Deliverable |
|----------|---------|-------------|-------|-------------|
| 1 | Admin dashboard | FR-ADM-10 | ✅ AW-01 | `AdminController.Dashboard` (Admin Area) |
| 2 | User management | FR-ADM-01 | ❌ Proposed | User list, deactivate/reactivate |
| 3 | Course approval workflow | FR-ADM-02 | ❌ Proposed | Pending courses list, approve/reject actions |
| 4 | Category and tag management | FR-ADM-03, FR-ADM-04 | ❌ Proposed | Category CRUD views |
| 5 | Sales and revenue reports | FR-ADM-05, FR-ADM-06 | ❌ Proposed | Reports views with Chart.js |
| 6 | Platform settings | FR-ADM-07 | ❌ Proposed | Settings management views |

**Acceptance Criteria:**
- [ ] Admin dashboard displays key metrics (users, courses, revenue)
- [ ] Admin can list, view, deactivate, reactivate users
- [ ] Admin can review pending courses and approve/reject
- [ ] Approval decision recorded with admin, time, reason
- [ ] Admin can manage categories and subcategories
- [ ] Sales and revenue reports display with charts
- [ ] Platform settings editable by admin

---

## 12. Responsive Behavior

### 12.1 Breakpoint Strategy

**Bootstrap 5 Breakpoints:**
- xs (default): 0-575px (Mobile portrait)
- sm: 576-767px (Mobile landscape)
- md: 768-991px (Tablet)
- lg: 992-1199px (Desktop)
- xl: 1200-1399px (Large desktop)
- xxl: 1400px+ (Extra large desktop)

**EduHub Conventions:**
- **Mobile-first:** Default styles for mobile, progressively enhance for larger screens
- **Figma targets:** 390px (mobile), 768-834px (tablet), 1440px (desktop)

### 12.2 Navigation Responsive Behavior

**Public Header:**
- Desktop (≥992px): Full horizontal navigation
- Mobile (<992px): Hamburger menu, offcanvas drawer

**Workspace Sidebar:**
- Desktop (≥992px): Fixed left sidebar (240px)
- Mobile (<992px): Offcanvas drawer, top bar with hamburger

**Implementation:** See [responsive-guidelines.md](responsive-guidelines.md) §2.

### 12.3 Grid and Layout Responsive Behavior

**Course Directory:**
- Desktop (≥1200px): 4 columns
- Tablet (768-1199px): 2-3 columns
- Mobile (<768px): 1 column (stacked)

**Dashboard Widgets:**
- Desktop (≥992px): 4 columns
- Tablet (768-991px): 2 columns
- Mobile (<768px): 1 column (stacked)

**Forms:**
- Desktop (≥768px): Two-column inputs where appropriate
- Mobile (<768px): Single column, stacked

**Implementation:** See [responsive-guidelines.md](responsive-guidelines.md) §4-5.

### 12.4 Video Player Responsive Behavior

**Desktop (≥992px):**
- Fixed curriculum sidebar (280px) + video player

**Tablet/Mobile (<992px):**
- Curriculum collapses to offcanvas drawer
- Video expands to full width
- Tabs remain below video

**Implementation:** See [responsive-guidelines.md](responsive-guidelines.md) §10.

---

## 13. Accessibility Verification

### 13.1 WCAG 2.2 Level AA Requirements

**Reference:** [responsive-guidelines.md](responsive-guidelines.md) §11

**Key Requirements:**
1. **Text Alternatives (1.1.1):** All images have descriptive alt text
2. **Captions (1.2.1):** Video content includes captions/subtitles
3. **Color Contrast (1.4.3):** Minimum 4.5:1 for normal text, 3:1 for large text
4. **Keyboard Accessible (2.1.1):** All interactive elements operable via keyboard
5. **Touch Targets (2.5.8):** Minimum 44×44px touch targets
6. **Focus Visible (2.4.7):** Focus indicators visible (3:1 contrast)
7. **Labels and Instructions (3.3.2):** Form inputs have associated labels
8. **Status Messages (4.1.3):** Status messages announced to screen readers

### 13.2 Testing Tools

**Automated:**
- **axe DevTools** (browser extension) — WCAG violation detection
- **WAVE** (WebAIM) — Visual accessibility evaluation
- **Lighthouse** (Chrome DevTools) — Accessibility score
- **Pa11y** (CLI) — Automated accessibility testing in CI/CD

**Manual:**
- **Keyboard navigation:** Tab through all interactive elements
- **Screen reader testing:** NVDA (Windows), VoiceOver (macOS/iOS), TalkBack (Android)
- **Zoom testing:** 200% zoom without layout break
- **Touch target testing:** Mobile device or DevTools emulation
- **Color contrast testing:** Colour Contrast Analyser (CCA) tool

### 13.3 Per-Page Accessibility Checklist

- [ ] All images have alt text
- [ ] Forms have labels and validation messages
- [ ] Color contrast ≥ 4.5:1 for text
- [ ] Touch targets ≥ 44×44px on mobile
- [ ] Keyboard navigation works (no traps)
- [ ] Focus indicators visible (2px outline, 3:1 contrast)
- [ ] Semantic HTML landmarks used (`<nav>`, `<main>`, `<aside>`, `<footer>`)
- [ ] Heading hierarchy correct (H1 → H2 → H3)
- [ ] ARIA attributes correct (if used)
- [ ] Screen reader announcements tested
- [ ] Responsive layouts do not break
- [ ] Video captions/subtitles present

### 13.4 Accessibility Verification Schedule

**Per Feature (During Development):**
- Developer runs axe DevTools on new views
- Keyboard navigation tested before code review

**Per Phase (End of Phase):**
- Full accessibility audit with WAVE and Lighthouse
- Screen reader testing on representative pages
- Touch target verification on mobile devices

**Before Launch:**
- Comprehensive accessibility audit by external auditor
- Full WCAG 2.2 Level AA compliance verification
- Assistive technology user testing (if feasible)

---

## 14. Playwright Visual Testing Strategy

### 14.1 Testing Scope

**Reference:** [10-testing-and-deployment.md](../architecture/10-testing-and-deployment.md)

**Playwright Tests:**
- End-to-end workflows (enrollment, course player, quiz taking)
- Visual regression testing (screenshot comparison)
- Accessibility testing (axe-core integration)
- Responsive testing (multiple viewports)

### 14.2 Test Structure

**Location:** `tests/EduHub.IntegrationTests/Playwright/`

**Example Test:**
```csharp
using Microsoft.Playwright;
using Xunit;

namespace EduHub.IntegrationTests.Playwright;

public class CourseEnrollmentTests : IAsyncLifetime
{
    private IPlaywright _playwright = null!;
    private IBrowser _browser = null!;
    private IPage _page = null!;

    public async Task InitializeAsync()
    {
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new() { Headless = true });
        _page = await _browser.NewPageAsync();
    }

    [Fact]
    public async Task StudentCanEnrollInFreeCourse()
    {
        // Navigate to course directory
        await _page.GotoAsync("https://localhost:5001/courses");
        
        // Find first free course
        var freeCourseCard = _page.Locator(".course-card:has-text('Free')").First;
        await freeCourseCard.ClickAsync();
        
        // Click Enroll button
        await _page.ClickAsync("button:has-text('Enroll Now')");
        
        // Verify enrollment confirmation
        await Assertions.Expect(_page.Locator(".alert-success")).ToContainTextAsync("Enrolled successfully");
        
        // Verify course appears in My Courses
        await _page.GotoAsync("https://localhost:5001/student/courses");
        await Assertions.Expect(_page.Locator(".course-card")).ToContainTextAsync("Introduction to Web Development");
    }

    [Fact]
    public async Task CoursePlayerLayoutResponsive()
    {
        // Desktop viewport
        await _page.SetViewportSizeAsync(1440, 900);
        await _page.GotoAsync("https://localhost:5001/courses/1/player");
        
        // Verify sidebar visible on desktop
        await Assertions.Expect(_page.Locator(".course-sidebar")).ToBeVisibleAsync();
        await _page.ScreenshotAsync(new() { Path = "screenshots/player-desktop.png" });
        
        // Mobile viewport
        await _page.SetViewportSizeAsync(390, 844);
        await _page.GotoAsync("https://localhost:5001/courses/1/player");
        
        // Verify sidebar hidden on mobile
        await Assertions.Expect(_page.Locator(".course-sidebar")).Not.ToBeVisibleAsync();
        
        // Verify offcanvas button present
        await Assertions.Expect(_page.Locator("button[data-bs-toggle='offcanvas']")).ToBeVisibleAsync();
        await _page.ScreenshotAsync(new() { Path = "screenshots/player-mobile.png" });
    }

    public async Task DisposeAsync()
    {
        await _page.CloseAsync();
        await _browser.CloseAsync();
        _playwright.Dispose();
    }
}
```

### 14.3 Visual Regression Testing

**Strategy:**
1. Capture baseline screenshots of key views
2. On subsequent test runs, compare new screenshots to baseline
3. Flag differences exceeding threshold (e.g., 0.1% pixel difference)
4. Manually review flagged differences and update baseline if intentional

**Key Views to Test:**
- Landing page (desktop, tablet, mobile)
- Course directory (desktop, mobile)
- Course detail page (desktop, mobile)
- Course player (desktop, tablet, mobile)
- Student dashboard (desktop, mobile)
- Instructor dashboard (desktop, mobile)
- Admin dashboard (desktop)
- Authentication screens (desktop, mobile)
- Enrollment flow (all steps, desktop and mobile)

### 14.4 Accessibility Testing with Playwright

**Strategy:** Integrate axe-core for automated accessibility checks.

**Example:**
```csharp
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;
using Xunit;

namespace EduHub.IntegrationTests.Playwright;

public class AccessibilityTests : IAsyncLifetime
{
    private IPlaywright _playwright = null!;
    private IBrowser _browser = null!;
    private IPage _page = null!;

    public async Task InitializeAsync()
    {
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync();
        _page = await _browser.NewPageAsync();
    }

    [Theory]
    [InlineData("https://localhost:5001/")]
    [InlineData("https://localhost:5001/courses")]
    [InlineData("https://localhost:5001/signin")]
    public async Task PageShouldHaveNoAccessibilityViolations(string url)
    {
        await _page.GotoAsync(url);
        
        var results = await _page.RunAxe();
        
        Assert.Empty(results.Violations);
    }

    public async Task DisposeAsync()
    {
        await _page.CloseAsync();
        await _browser.CloseAsync();
        _playwright.Dispose();
    }
}
```

---

## 15. Acceptance Criteria

### 15.1 Per-Phase Acceptance Criteria

**See §11 (Feature Implementation Order) for detailed per-phase criteria.**

### 15.2 Global Frontend Acceptance Criteria

**Architecture:**
- [ ] Three-layer separation enforced (no business logic in Web layer)
- [ ] All controller actions return view models, never entities or DTOs
- [ ] Server-side authorization enforced on all protected routes
- [ ] Architecture tests pass (EduHub.UnitTests)

**Layouts and Navigation:**
- [ ] Public, Auth, and Workspace layouts implemented
- [ ] Navigation changes based on role (Guest, Student, Instructor, Admin)
- [ ] Sidebar navigation works for all roles
- [ ] Mobile navigation collapses to offcanvas drawer

**Responsive Behavior:**
- [ ] All views tested at 390px (mobile), 768px (tablet), 1440px (desktop)
- [ ] Touch targets ≥ 44×44px on mobile
- [ ] No horizontal scroll on any viewport
- [ ] Text remains readable at 200% zoom

**Accessibility:**
- [ ] All images have descriptive alt text
- [ ] Forms have associated labels and validation messages
- [ ] Color contrast ≥ 4.5:1 for normal text
- [ ] Keyboard navigation works (no traps, logical tab order)
- [ ] Focus indicators visible (2px outline, 3:1 contrast)
- [ ] Screen reader announces page titles, errors, status messages
- [ ] Video captions/subtitles present
- [ ] axe DevTools reports 0 violations
- [ ] Lighthouse accessibility score ≥ 90

**Components:**
- [ ] All 31 components from component-library.md implemented
- [ ] Reusable partial views created for presentational components
- [ ] ViewComponents created for data-driven components
- [ ] Components follow Bootstrap 5 conventions
- [ ] Components use design tokens from eduhub-variables.css

**JavaScript:**
- [ ] Video.js player functional with progress tracking
- [ ] Chart.js dashboards render correctly
- [ ] Form validation works (client-side enhancement, server-side required)
- [ ] Course builder drag-and-drop functional
- [ ] Quiz player interactive
- [ ] Toast notifications display on success/error
- [ ] No console errors in production build

**Visual Testing:**
- [ ] Playwright tests cover all critical workflows
- [ ] Visual regression tests capture baseline screenshots
- [ ] Accessibility tests run on key pages (0 violations)
- [ ] Responsive tests verify layout at 390px, 768px, 1440px

**Browser Compatibility:**
- [ ] Chrome (latest)
- [ ] Firefox (latest)
- [ ] Edge (latest)
- [ ] Safari (latest, macOS and iOS)
- [ ] Samsung Internet (latest, Android)

**Performance:**
- [ ] Lighthouse Performance score ≥ 80
- [ ] First Contentful Paint < 2s
- [ ] Largest Contentful Paint < 2.5s
- [ ] Cumulative Layout Shift < 0.1
- [ ] Images lazy-loaded where appropriate
- [ ] CSS and JS minified and bundled

---

## Skipped

**Not checked:**
- Exact Figma color palette extraction (tokens marked TBD pending design review)
- Exact spacing and shadow values (tokens marked TBD)
- Typography scale beyond button font (Inter 13px/600 observed, rest TBD)
- Instructor workspace Figma designs (not designed, proposed patterns used)
- Admin workspace tablet/mobile variants (not designed, proposed patterns used)
- Assignment portal implementation (not in approved requirements, design-only feature)

**Risks:**
- Design token TBD values must be finalized before full CSS implementation
- Instructor and Admin workspace UX patterns are proposed, not validated by Figma designs
- Responsive behavior for workspace screens beyond Student is inferred from Student patterns
- Accessibility verification requires external audit and assistive technology user testing before claiming full WCAG 2.2 AA compliance

---

**Document Status:** Ready for Implementation  
**Next Steps:**
1. Finalize design tokens (extract from Figma or design team)
2. Begin Phase 1 implementation (layouts and authentication)
3. Conduct accessibility audit at end of Phase 1
4. Establish Playwright visual testing baseline screenshots
