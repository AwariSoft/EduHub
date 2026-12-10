using EduHub.Data.Entities;

namespace EduHub.Services.InstructorVerification;

public static class InstructorDocumentValidation
{
    /// <summary>Bound actual bytes, including non-seekable streams. Never trust a browser Content-Length.</summary>
    public static async Task<byte[]> ReadBoundedAsync(Stream source, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        using var result = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await source.ReadAsync(buffer.AsMemory(), ct)) != 0)
        {
            if (result.Length + read > InstructorDocument.MaxBytes)
                throw new ArgumentException("Evidence must be no larger than 5 MB.");
            result.Write(buffer, 0, read);
        }
        if (result.Length == 0) throw new ArgumentException("Evidence is empty.");
        return result.ToArray();
    }

    public static string Validate(InstructorDocumentType type, string fileName, ReadOnlySpan<byte> content)
    {
        if (!Enum.IsDefined(type) || string.IsNullOrWhiteSpace(fileName) || fileName.Length > 255 ||
            fileName != fileName.Trim() || fileName.Any(c => char.IsControl(c) || c is '/' or '\\' or ':' ||
                char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format) ||
            content.Length == 0 || content.Length > InstructorDocument.MaxBytes)
            throw new ArgumentException("Invalid evidence file.");
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (extension == ".pdf" && content.Length >= 8 && content.StartsWith("%PDF-"u8))
            return "application/pdf";
        if (type == InstructorDocumentType.Certificate)
        {
            if (extension is ".jpg" or ".jpeg" && content.Length >= 5 &&
                content.StartsWith(new byte[] { 0xff, 0xd8, 0xff }) && content.EndsWith(new byte[] { 0xff, 0xd9 }))
                return "image/jpeg";
            if (extension == ".png" && content.Length >= 20 &&
                content.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
                return "image/png";
        }
        // Signatures are only a screening check, never a malware verdict or a complete format parser.
        throw new ArgumentException("Use a PDF CV or a PDF, JPEG or PNG certificate with a matching file signature.");
    }
}
