namespace EduHub.Web.ViewModels.Shared;

public sealed record AlertViewModel(string Tone, string Message);

public sealed record EmptyStateViewModel(string Icon, string Title, string? Message = null);

public sealed record NavItem(string Label, string Icon, string? Href, bool IsActive = false);

public sealed class WorkspaceSidebarViewModel
{
    public string Title { get; init; } = string.Empty;
    public IReadOnlyList<NavItem> Items { get; init; } = Array.Empty<NavItem>();
}
