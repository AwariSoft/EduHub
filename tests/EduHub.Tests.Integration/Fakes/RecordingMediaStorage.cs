using EduHub.Data.Storage;

namespace EduHub.Tests.Integration.Fakes;

/// <summary>
/// In-memory stand-in for blob storage. Records deletes so tests can assert cleanup without Azurite.
/// Operations that the curriculum tests never reach throw, so a missing fake fails loudly.
/// </summary>
public sealed class RecordingMediaStorage : IMediaStorage
{
    private readonly object _gate = new();
    // Enabled only by the media-security test class. Other tests retain fail-loud behavior.
    public bool EnableRoundTrip { get; set; }
    private readonly System.Collections.Concurrent.ConcurrentDictionary<(string, string), byte[]> _blobs = new();
    public int StoredCount => _blobs.Count;
    private readonly List<(string Container, string Blob)> _deleted = new();

    public IReadOnlyList<(string Container, string Blob)> Deleted
    {
        get { lock (_gate) return _deleted.ToList(); }
    }

    public Task<bool> DeleteAsync(string container, string blobName, CancellationToken ct = default)
    {
        lock (_gate) _deleted.Add((container, blobName));
        if (EnableRoundTrip) _blobs.TryRemove((container, blobName), out _);
        return Task.FromResult(true);
    }

    public Uri CreateUploadUri(string container, string blobName, DateTimeOffset expiresAtUtc) => throw new NotSupportedException();
    public Uri CreateReadUri(string container, string blobName, DateTimeOffset startsAtUtc, DateTimeOffset expiresAtUtc)
    {
        if (!EnableRoundTrip) throw new NotSupportedException();
        var signer = new AzureBlobMediaStorage(new Azure.Storage.Blobs.BlobServiceClient("UseDevelopmentStorage=true"));
        return signer.CreateReadUri(container, blobName, startsAtUtc, expiresAtUtc);
    }
    public Task<BlobInfo?> GetInfoAsync(string container, string blobName, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<byte[]> ReadHeadAsync(string container, string blobName, int count, CancellationToken ct = default) => throw new NotSupportedException();
    public Task DownloadToFileAsync(string container, string blobName, string localPath, CancellationToken ct = default)
    {
        if (!EnableRoundTrip) throw new NotSupportedException();
        if (!_blobs.TryGetValue((container, blobName), out var bytes)) throw new FileNotFoundException(blobName);
        return File.WriteAllBytesAsync(localPath, bytes, ct);
    }
    public async Task UploadFileAsync(string container, string blobName, string localPath, string contentType, CancellationToken ct = default)
    {
        if (!EnableRoundTrip) throw new NotSupportedException();
        _blobs[(container, blobName)] = await File.ReadAllBytesAsync(localPath, ct);
    }
}
