using System.Text;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Html;

namespace EduHub.Web.Infrastructure;

/// <summary>Restricted formatting syntax. Only constant HTML tags are emitted; every user text fragment is encoded.</summary>
public static partial class CourseDescriptionFormatter
{
    [GeneratedRegex(@"\*\*([^*\r\n]+)\*\*|\*([^*\r\n]+)\*", RegexOptions.NonBacktracking)]
    private static partial Regex InlinePattern();

    private static void Inline(StringBuilder html, string value)
    {
        var position = 0;
        foreach (Match m in InlinePattern().Matches(value))
        {
            html.Append(HtmlEncoder.Default.Encode(value[position..m.Index]));
            var bold = m.Groups[1].Success;
            html.Append(bold ? "<strong>" : "<em>");
            html.Append(HtmlEncoder.Default.Encode(m.Groups[bold ? 1 : 2].Value));
            html.Append(bold ? "</strong>" : "</em>");
            position = m.Index + m.Length;
        }
        html.Append(HtmlEncoder.Default.Encode(value[position..]));
    }

    public static IHtmlContent Render(string text, bool formatted)
    {
        var html = new StringBuilder();
        var inList = false;
        foreach (var line in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            if (formatted && line.StartsWith("- ", StringComparison.Ordinal))
            {
                if (!inList) { html.Append("<ul>"); inList = true; }
                html.Append("<li>"); Inline(html, line[2..]); html.Append("</li>");
                continue;
            }
            if (inList) { html.Append("</ul>"); inList = false; }
            if (line.Length == 0) { html.Append("<br>"); continue; }
            html.Append("<p>");
            if (formatted) Inline(html, line); else html.Append(HtmlEncoder.Default.Encode(line));
            html.Append("</p>");
        }
        if (inList) html.Append("</ul>");
        return new HtmlString(html.ToString());
    }
}
