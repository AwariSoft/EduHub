namespace EduHub.Data.Storage;

public sealed record BlobInfo(long Length);

/// <summary>
/// Blob operations used by the media pipeline. Callers pass container and blob names only. Access is granted
/// through short-lived SAS URIs; account keys and connection strings are never returned to callers.
/// </summary>
public interface IMediaStorage
{
    /// <summary>Create-and-write SAS for one blob, valid until <paramref name="expiresAtUtc"/>.</summary>
    Uri CreateUploadUri(string container, string blobName, DateTimeOffset expiresAtUtc);

    /// <summary>Read-only SAS for one blob, valid from <paramref name="startsAtUtc"/> until <paramref name="expiresAtUtc"/>.</summary>
    Uri CreateReadUri(string container, string blobName, DateTimeOffset startsAtUtc, DateTimeOffset expiresAtUtc);

    /// <summary>Returns the blob length, or null when the blob does not exist.</summary>
    Task<BlobInfo?> GetInfoAsync(string container, string blobName, CancellationToken ct = default);

    /// <summary>Returns up to <paramref name="count"/> leading bytes, for content signature checks.</summary>
    Task<byte[]> ReadHeadAsync(string container, string blobName, int count, CancellationToken ct = default);

    Task DownloadToFileAsync(string container, string blobName, string localPath, CancellationToken ct = default);

    Task UploadFileAsync(string container, string blobName, string localPath, string contentType, CancellationToken ct = default);

    /// <summary>Deletes the blob if present. Returns false when it did not exist.</summary>
    Task<bool> DeleteAsync(string container, string blobName, CancellationToken ct = default);
}
