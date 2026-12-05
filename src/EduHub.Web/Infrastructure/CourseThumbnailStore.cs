using System.ComponentModel.DataAnnotations;
using EduHub.Services.Courses;
using SkiaSharp;

namespace EduHub.Web.Infrastructure;

/// <summary>Local, private course thumbnail files. Never store a user filename or raw upload.</summary>
public sealed class CourseThumbnailStore(IWebHostEnvironment environment, IConfiguration configuration)
{
    public const int MaxBytes = 5 * 1024 * 1024;
    public const int MaxRequestBytes = MaxBytes + 256 * 1024;
    private string Root
    {
        get
        {
            var root = Path.GetFullPath(configuration["CourseThumbnails:Root"] ??
                Path.Combine(environment.ContentRootPath, "App_Data", "course-thumbnails"));
            if (!string.IsNullOrWhiteSpace(environment.WebRootPath))
            {
                var relative = Path.GetRelativePath(Path.GetFullPath(environment.WebRootPath), root);
                if (!Path.IsPathRooted(relative) && relative != ".." &&
                    !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                    throw new InvalidOperationException("Course thumbnail storage must be outside the web root.");
            }
            return root;
        }
    }

    public string? Resolve(string? key)
    {
        if (!CourseThumbnailKey.IsValid(key)) return null;
        return Path.Combine(Root, key!);
    }

    public void DiscardUncommitted(string? key)
    {
        if (!CourseThumbnailKey.IsValid(key)) return;
        try { File.Delete(Resolve(key)!); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    public async Task<string> SaveAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length <= 0 || file.Length > MaxBytes)
            throw new ValidationException("Choose a JPG or PNG image no larger than 5 MB.");
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext is not (".jpg" or ".jpeg" or ".png"))
            throw new ValidationException("Only JPG and PNG images are supported.");
        using var input = new MemoryStream();
        await file.CopyToAsync(input, ct);
        if (input.Length <= 0 || input.Length > MaxBytes) throw new ValidationException("Invalid image size.");
        ct.ThrowIfCancellationRequested();
        var bytes = input.ToArray();
        var pngSignature = new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 };
        var matchesPng = bytes.AsSpan().StartsWith(pngSignature);
        var matchesJpeg = bytes.Length >= 3 && bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255;
        if (ext == ".png" ? !matchesPng : !matchesJpeg)
            throw new ValidationException("The file content does not match the selected image type.");
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        if (codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png) ||
            (ext == ".png") != (codec.EncodedFormat == SKEncodedImageFormat.Png))
            throw new ValidationException("The file is not a valid JPG or PNG image matching its extension.");
        var info = codec.Info;
        if (info.Width < 1 || info.Height < 1 || info.Width > 4096 || info.Height > 4096 ||
            (long)info.Width * info.Height > 12_000_000 || codec.FrameCount > 1)
            throw new ValidationException("Use a single-frame image no larger than 4096 pixels per side and 12 megapixels.");
        var target = new SKImageInfo(info.Width, info.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap(target);
        if (bitmap.GetPixels() == IntPtr.Zero || codec.GetPixels(target, bitmap.GetPixels()) != SKCodecResult.Success)
            throw new ValidationException("The image is incomplete or cannot be decoded.");
        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        if (encoded is null || encoded.Size <= 0 || encoded.Size > 24 * 1024 * 1024)
            throw new ValidationException("The decoded image is too large. Try a smaller image.");
        var key = CourseThumbnailKey.New();
        var path = Resolve(key)!;
        Directory.CreateDirectory(Root);
        var created = false;
        try
        {
            await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
            created = true;
            await output.WriteAsync(encoded.ToArray(), ct);
            await output.FlushAsync(ct);
        }
        catch
        {
            // Unique path; never delete a currently referenced image on replacement.
            if (created) DiscardUncommitted(key);
            throw;
        }
        return key;
    }
}
