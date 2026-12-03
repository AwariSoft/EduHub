using EduHub.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.ViewComponents;

public class WorkspaceSidebarViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(string area)
    {
        // Items without a route are rendered as disabled: their modules are not built yet (see PROJECT_STATUS.md).
        IReadOnlyList<NavItem> items = area switch
        {
            "Student" =>
            [
                new NavItem("Dashboard", "fa-gauge-high", Url.Action("Index", "Dashboard", new { area = "Student" })),
                new NavItem("Explore Courses", "fa-compass", Url.Content("~/courses")),
                new NavItem("My Learning", "fa-book-open", Url.Action("Index", "Learning", new { area = "Student" })),
                new NavItem("My Certificates", "fa-award", Url.Action("Index", "Certificates", new { area = "Student" })),
                new NavItem("My Profile", "fa-user", Url.Action("Index", "Profile", new { area = "" })),
                new NavItem("Notifications", "fa-bell", Url.Action("Index", "Notifications", new { area = "" })),
                new NavItem("Settings", "fa-gear", Url.Action("ChangePassword", "Account", new { area = "" })),
                new NavItem("Cart", "fa-cart-shopping", Url.Action("Index", "Cart", new { area = "Student" })),
                new NavItem("Orders", "fa-receipt", Url.Action("Index", "Orders", new { area = "Student" })),
                new NavItem("Learning Paths", "fa-route", Url.Action("Index", "LearningPaths", new { area = "" })),
            ],
            "Instructor" =>
            [
                new NavItem("Dashboard", "fa-gauge-high", Url.Action("Index", "Dashboard", new { area = "Instructor" })),
                new NavItem("My Courses", "fa-book", Url.Action("Index", "Courses", new { area = "Instructor" })),
                new NavItem("Create Course", "fa-pen-ruler", Url.Action("Create", "Courses", new { area = "Instructor" })),
                new NavItem("Students", "fa-users", Url.Action("Index", "Students", new { area = "Instructor" })),
                new NavItem("Q&A", "fa-comments", Url.Action("Index", "Courses", new { area = "Instructor", task = "questions" })),
                new NavItem("Announcements", "fa-bullhorn", Url.Action("Index", "Courses", new { area = "Instructor", task = "announcements" })),
                new NavItem("Course Analytics", "fa-chart-line", Url.Action("Index", "Analytics", new { area = "Instructor" })),
            ],
            "Admin" =>
            [
                new NavItem("Dashboard", "fa-gauge-high", Url.Action("Index", "Dashboard", new { area = "Admin" })),
                new NavItem("Course Approvals", "fa-circle-check", Url.Action("Index", "CourseApprovals", new { area = "Admin" })),
                new NavItem("User Management", "fa-users", Url.Action("Index", "Users", new { area = "Admin" })),
                new NavItem("Payments", "fa-credit-card", Url.Action("Index", "Payments", new { area = "Admin" })),
                new NavItem("Instructor applications", "fa-user-check", Url.Action("Index", "InstructorApplications", new { area = "Admin" })),
                new NavItem("Learning paths", "fa-route", Url.Action("Index", "LearningPaths", new { area = "Admin" })),
                new NavItem("Categories", "fa-tags", Url.Action("Index", "Categories", new { area = "Admin" })),
                new NavItem("Sales reports", "fa-file-invoice-dollar", Url.Action("Sales", "Reports", new { area="Admin" })),
                new NavItem("Revenue analytics", "fa-chart-line", Url.Action("Revenue", "Reports", new { area="Admin" })),
                new NavItem("Platform settings", "fa-sliders", Url.Action("Index", "PlatformSettings", new { area = "Admin" })),
            ],
            _ => [],
        };

        var path = HttpContext.Request.Path.Value ?? string.Empty;
        var routeController = ViewContext.RouteData.Values["controller"]?.ToString();
        var routeAction = ViewContext.RouteData.Values["action"]?.ToString();
        var task = HttpContext.Request.Query["task"].ToString();
        bool InstructorActive(string label) => label switch
        {
            "Dashboard" => routeController == "Dashboard",
            "Course Analytics" => routeController == "Analytics",
            "My Courses" => (routeController == "Courses" && routeAction != "Create" && task is not ("students" or "questions" or "announcements")) || routeController == "Curriculum",
            "Create Course" => routeController == "Courses" && routeAction == "Create",
            "Students" => routeController == "Students" || routeController == "Courses" && task == "students",
            "Q&A" => routeController == "Qa" || routeController == "Courses" && task == "questions",
            "Announcements" => routeController == "Announcements" || routeController == "Courses" && task == "announcements",
            _ => false
        };
        bool StudentActive(NavItem item) => item.Label switch
        {
            "Dashboard" => routeController == "Dashboard",
            "My Profile" => routeController == "Profile",
            "My Learning" => routeController == "Learning",
            _ => item.Href is not null && (path.Equals(item.Href, StringComparison.OrdinalIgnoreCase) || path.StartsWith(item.Href.TrimEnd('/') + "/", StringComparison.OrdinalIgnoreCase))
        };
        var marked = items
            .Select(i => i with { IsActive = i.Href is not null && (area == "Instructor" ? InstructorActive(i.Label) : area == "Student" ? StudentActive(i) : (path.Equals(i.Href, StringComparison.OrdinalIgnoreCase) || (i.Label != "Dashboard" && path.StartsWith(i.Href.TrimEnd('/') + "/", StringComparison.OrdinalIgnoreCase)))) })
            .ToList();

        return View(new WorkspaceSidebarViewModel
        {
            Title = area switch
            {
                "Student" => "Student workspace",
                "Instructor" => "Instructor workspace",
                _ => "Admin workspace",
            },
            Items = marked,
        });
    }
}
