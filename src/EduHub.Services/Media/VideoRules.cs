namespace EduHub.Services.Media;

/// <summary>
/// Pure upload rules: declared type allowlist, magic-byte content check and server-generated blob names.
/// No I/O, so they can be unit-tested without Azure or FFmpeg.
/// </summary>
public static class VideoRules
{
    public const string Mp4 = "video/mp4";
    public const string WebM = "video/webm";

    private static readonly byte[] EbmlMagic = [0x1A, 0x45, 0xDF, 0xA3];
    private static readonly byte[] FtypMarker = "ftyp"u8.ToArray();

    /// <summary>Returns the server-side extension for an allowed declared type, or null when the type is not allowed.</summary>
    public static string? ExtensionFor(string? contentType) => contentType switch
    {
        Mp4 => ".mp4",
        WebM => ".webm",
        _ => null,
    };

    /// <summary>
    /// Checks the first bytes of the file against the declared type. MP4 carries "ftyp" at offset 4;
    /// WebM (Matroska) starts with the EBML header. The client's declared type alone is never trusted.
    /// </summary>
    public static bool MatchesContent(string contentType, ReadOnlySpan<byte> head) => contentType switch
    {
        Mp4 => head.Length >= 8 && head.Slice(4, 4).SequenceEqual(FtypMarker),
        WebM => head.Length >= EbmlMagic.Length && head[..EbmlMagic.Length].SequenceEqual(EbmlMagic),
        _ => false,
    };

    /// <summary>Blob name built only from a new GUID and a fixed extension. Client file names are never used.</summary>
    public static string NewBlobName(string extension) => $"{Guid.NewGuid():N}{extension}";
}

/// <summary>
/// Read URLs are signed for fixed windows so that a page can reuse a URL for the whole window.
/// A URL issued at any time is valid from its window start until the window end, which is at least one full bucket away.
/// </summary>
public static class PlaybackWindow
{
    public static (DateTimeOffset StartsAtUtc, DateTimeOffset ExpiresAtUtc) For(DateTimeOffset nowUtc, int bucketMinutes)
    {
        if (bucketMinutes < 1) throw new ArgumentOutOfRangeException(nameof(bucketMinutes));

        var bucket = TimeSpan.FromMinutes(bucketMinutes).Ticks;
        var startTicks = nowUtc.UtcTicks / bucket * bucket;
        var start = new DateTimeOffset(startTicks, TimeSpan.Zero);
        return (start, start.AddMinutes(bucketMinutes));
    }
}
