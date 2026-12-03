using System.ComponentModel.DataAnnotations;
using SkiaSharp;
namespace EduHub.Web.Infrastructure;
public static class ProfileAvatarEncoder
{
    public const int MaxBytes = 2 * 1024 * 1024;
    public static async Task<byte[]> EncodeAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length <= 0 || file.Length > MaxBytes) throw new ValidationException("Choose a JPG or PNG no larger than 2 MB.");
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext is not (".jpg" or ".jpeg" or ".png")) throw new ValidationException("Only JPG and PNG images are supported.");
        using var input = new MemoryStream();
        await file.CopyToAsync(input, ct);
        if (input.Length <= 0 || input.Length > MaxBytes) throw new ValidationException("Invalid image size.");
        using var data = SKData.CreateCopy(input.ToArray());
        using var codec = SKCodec.Create(data);
        if (codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png) ||
            (ext == ".png") != (codec.EncodedFormat == SKEncodedImageFormat.Png)) throw new ValidationException("Invalid image content.");
        var info = codec.Info;
        if (info.Width < 1 || info.Height < 1 || info.Width > 4096 || info.Height > 4096 ||
            (long)info.Width * info.Height > 12_000_000 || codec.FrameCount > 1) throw new ValidationException("Image dimensions exceed the supported limit.");
        var target = new SKImageInfo(info.Width, info.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap(target);
        if (bitmap.GetPixels() == IntPtr.Zero || codec.GetPixels(target, bitmap.GetPixels()) != SKCodecResult.Success)
            throw new ValidationException("Image decoding failed.");
        var scale = Math.Min(1.0, 512.0 / Math.Max(info.Width, info.Height));
        var resized = new SKImageInfo(Math.Max(1,(int)Math.Round(info.Width*scale)), Math.Max(1,(int)Math.Round(info.Height*scale)), SKColorType.Rgba8888, SKAlphaType.Premul);
        using var output = new SKBitmap(resized);
        using var canvas = new SKCanvas(output);
        canvas.Clear(SKColors.Transparent);
        using var source = SKImage.FromBitmap(bitmap);
        canvas.DrawImage(source, new SKRect(0,0,resized.Width,resized.Height), new SKSamplingOptions(SKFilterMode.Linear));
        canvas.Flush();
        using var image = SKImage.FromBitmap(output);
        using var encoded = image.Encode(SKEncodedImageFormat.Png,100);
        if (encoded is null || encoded.Size <= 0 || encoded.Size > MaxBytes) throw new ValidationException("Try a smaller image.");
        return encoded.ToArray();
    }
}
