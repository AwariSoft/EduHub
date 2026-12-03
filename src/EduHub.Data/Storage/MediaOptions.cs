namespace EduHub.Data.Storage;

/// <summary>
/// Bound from the "Media" configuration section. Secrets are never stored in source control:
/// locally use user-secrets for <see cref="ConnectionString"/>; in production use Key Vault or App Settings,
/// or leave it empty and use <see cref="AccountUri"/> with a managed identity (see docs/operations/media-storage.md).
/// </summary>
public class MediaOptions
{
    public const string Section = "Media";

    /// <summary>Azure Storage connection string used for local development (Azurite: "UseDevelopmentStorage=true").</summary>
    public string? ConnectionString { get; set; }

    /// <summary>Blob service URI for production (for example https://account.blob.core.windows.net). Used when <see cref="ConnectionString"/> is empty.</summary>
    public string? AccountUri { get; set; }

    /// <summary>Private container for original uploads. Deleted after processing.</summary>
    public string UploadsContainer { get; set; } = "uploads";

    /// <summary>Private container for processed MP4 and poster JPEG.</summary>
    public string VideosContainer { get; set; } = "videos";

    public long MaxUploadBytes { get; set; } = 1L * 1024 * 1024 * 1024;

    /// <summary>Lifetime of the write-only upload SAS.</summary>
    public int UploadSasMinutes { get; set; } = 60;

    /// <summary>Playback SAS expiry is rounded up to this window so viewers share one URL per window (AD-02).</summary>
    public int PlaybackBucketMinutes { get; set; } = 120;

    /// <summary>Directory containing ffmpeg and ffprobe; empty means resolve from PATH. Packaging is not decided (AD-01).</summary>
    public string FfmpegPath { get; set; } = string.Empty;

    /// <summary>Set to false in tests and on machines that should not process video.</summary>
    public bool WorkerEnabled { get; set; } = true;

    public int WorkerPollSeconds { get; set; } = 5;

    public int MaxProcessingAttempts { get; set; } = 3;

    /// <summary>A job stuck in Processing longer than this is re-queued.</summary>
    public int StuckProcessingMinutes { get; set; } = 30;
}
