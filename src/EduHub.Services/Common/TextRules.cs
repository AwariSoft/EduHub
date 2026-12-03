using System.ComponentModel.DataAnnotations;

namespace EduHub.Services.Common;

/// <summary>Server-side text validation for user-submitted content. Stored text is trimmed; rendering encodes it.</summary>
public static class TextRules
{
    public static string Require(string? value, int maxLength, string label)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > maxLength)
            throw new ValidationException($"{label} is required and must be at most {maxLength} characters.");
        return text;
    }
}
