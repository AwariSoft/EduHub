using System.ComponentModel.DataAnnotations;
using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using EduHub.Services.Courses;
using SkiaSharp;

namespace EduHub.Web.Infrastructure;

/// <summary>Private course thumbnails (local filesystem or Azure Blob). Never store a user filename or raw upload.</summary>
public sealed class CourseThumbnailStore(IWebHostEnvironment environment, IConfiguration configuration, IServiceProvider? services = null)
{
    public const int MaxBytes = 5 * 1024 * 1024;
    public const int MaxRequestBytes = MaxBytes + 256 * 1024;
    private bool UseAzure => (configuration["CourseThumbnails:Provider"] ?? "Local").Trim().ToUpperInvariant() switch
    {
        "LOCAL" => false,
        "AZUREBLOB" => true,
        _ => throw new InvalidOperationException("CourseThumbnails:Provider must be Local or AzureBlob.")
    };

    private readonly Lazy<BlobContainerClient> _container = new(() =>
    {
        var name = configuration["CourseThumbnails:Container"] ?? "thumbnails";
        if (name.Length < 3 || name.Length > 63 || !System.Text.RegularExpressions.Regex.IsMatch(name, "^[a-z0-9]+(?:-[a-z0-9]+)*$"))
            throw new InvalidOperationException("Invalid CourseThumbnails:Container name.");
        return (services ?? throw new InvalidOperationException("Azure thumbnail storage requires DI."))
            .GetRequiredService<BlobServiceClient>().GetBlobContainerClient(name);
    });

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

    public async Task<Stream?> OpenReadAsync(string? key, CancellationToken ct)
    {
        if (!CourseThumbnailKey.IsValid(key)) return null;
        if (UseAzure)
        {
            try
            {
                var response = await _container.Value.GetBlobClient(key!).DownloadStreamingAsync(new BlobDownloadOptions(), ct);
                return response.Value.Content;
            }
            catch (RequestFailedException ex) when (ex.Status == 404 && ex.ErrorCode == "BlobNotFound") { return null; }
        }
        try { return new FileStream(Resolve(key)!, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 81920, true); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    // Only call for a freshly generated key whose database write is known to have failed.
    public async Task DiscardUncommittedAsync(string? key)
    {
        if (!CourseThumbnailKey.IsValid(key)) return;
        try
        {
            if (UseAzure)
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                await _container.Value.GetBlobClient(key!).DeleteIfExistsAsync(cancellationToken: timeout.Token);
            }
            else File.Delete(Resolve(key)!);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or RequestFailedException or OperationCanceledException)
        {
            services?.GetService<ILogger<CourseThumbnailStore>>()?.LogWarning("Could not clean up an uncommitted thumbnail; retained for maintenance.");
        }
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
        if (UseAzure)
        {
            using var output = new MemoryStream(encoded.ToArray(), writable: false);
            try
            {
                await _container.Value.GetBlobClient(key).UploadAsync(output, new BlobUploadOptions
                {
                    HttpHeaders = new BlobHttpHeaders { ContentType = "image/png" },
                    Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All }
                }, ct);
            }
            catch (RequestFailedException ex)
            {
                // No cleanup on an ambiguous upload outcome or collision. Never delete another blob.
                throw new IOException("Thumbnail storage upload failed.", ex);
            }
            return key;
        }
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
            if (created) await DiscardUncommittedAsync(key);
            throw;
        }
        return key;
    }
}
