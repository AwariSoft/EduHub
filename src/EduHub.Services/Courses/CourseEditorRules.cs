namespace EduHub.Services.Courses;

public static class CourseLanguages
{
    public static IReadOnlyList<(string Code, string Name)> Options { get; } = Array.AsReadOnly(new[]
    {
        ("en", "English"), ("ar", "Arabic"), ("fr", "French"), ("de", "German"),
        ("es", "Spanish"), ("other", "Other")
    });
    public static bool IsValid(string? code) => string.IsNullOrWhiteSpace(code) || Options.Any(x => x.Code == code.Trim());
    public static string Name(string? code) => Options.FirstOrDefault(x => x.Code == code).Name ?? "Not specified";
}

public static class CourseThumbnailKey
{
    public static string New() => $"thumb-{Guid.NewGuid():N}.png";
    public static bool IsValid(string? key) => key is { Length: 42 } &&
        key.StartsWith("thumb-", StringComparison.Ordinal) && key.EndsWith(".png", StringComparison.Ordinal) &&
        Guid.TryParseExact(key.AsSpan(6, 32), "N", out _);
}
