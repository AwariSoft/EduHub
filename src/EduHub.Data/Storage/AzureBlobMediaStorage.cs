using Azure;
using Azure.Storage;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;

namespace EduHub.Data.Storage;

/// <summary>
/// Azure Blob adapter. With a shared-key client (Azurite) SAS is signed with the account key held inside the
/// client; with a token-credential client (Azure) SAS is signed with a user delegation key. Containers are
/// private and this class never changes container access levels.
/// </summary>
public sealed class AzureBlobMediaStorage : IMediaStorage
{
    private readonly BlobServiceClient _service;
    private readonly UserDelegationKeyCache _delegation;

    public AzureBlobMediaStorage(BlobServiceClient service)
    {
        _service = service;
        _delegation = new UserDelegationKeyCache(service);
    }

    public Uri CreateUploadUri(string container, string blobName, DateTimeOffset expiresAtUtc)
    {
        var now = DateTimeOffset.UtcNow;
        return Sign(BuildSas(container, blobName, BlobSasPermissions.Create | BlobSasPermissions.Write, now.AddMinutes(-5), expiresAtUtc),
            container, blobName);
    }

    public Uri CreateReadUri(string container, string blobName, DateTimeOffset startsAtUtc, DateTimeOffset expiresAtUtc) =>
        Sign(BuildSas(container, blobName, BlobSasPermissions.Read, startsAtUtc, expiresAtUtc), container, blobName);

    public async Task<BlobInfo?> GetInfoAsync(string container, string blobName, CancellationToken ct = default)
    {
        var blob = _service.GetBlobContainerClient(container).GetBlobClient(blobName);
        try
        {
            var props = await blob.GetPropertiesAsync(cancellationToken: ct);
            return new BlobInfo(props.Value.ContentLength);
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return null;
        }
    }

    public async Task<byte[]> ReadHeadAsync(string container, string blobName, int count, CancellationToken ct = default)
    {
        var blob = _service.GetBlobContainerClient(container).GetBlobClient(blobName);
        var response = await blob.DownloadStreamingAsync(new BlobDownloadOptions { Range = new HttpRange(0, count) }, ct);
        using var ms = new MemoryStream();
        await response.Value.Content.CopyToAsync(ms, ct);
        return ms.ToArray();
    }

    public async Task DownloadToFileAsync(string container, string blobName, string localPath, CancellationToken ct = default)
    {
        var blob = _service.GetBlobContainerClient(container).GetBlobClient(blobName);
        await blob.DownloadToAsync(localPath, ct);
    }

    public async Task UploadFileAsync(string container, string blobName, string localPath, string contentType, CancellationToken ct = default)
    {
        var blob = _service.GetBlobContainerClient(container).GetBlobClient(blobName);
        await using var stream = File.OpenRead(localPath);
        await blob.UploadAsync(stream, new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = contentType }
        }, ct);
    }

    public async Task<bool> DeleteAsync(string container, string blobName, CancellationToken ct = default)
    {
        var blob = _service.GetBlobContainerClient(container).GetBlobClient(blobName);
        var response = await blob.DeleteIfExistsAsync(DeleteSnapshotsOption.IncludeSnapshots, cancellationToken: ct);
        return response.Value;
    }

    private BlobSasBuilder BuildSas(string container, string blobName, BlobSasPermissions permissions,
        DateTimeOffset startsAt, DateTimeOffset expiresAt)
    {
        var builder = new BlobSasBuilder(permissions, expiresAt)
        {
            BlobContainerName = container,
            BlobName = blobName,
            Resource = "b",
            // Azurite's default loopback listener serves HTTP. Keep every remote SAS HTTPS-only.
            Protocol = permissions == BlobSasPermissions.Read && _service.Uri.IsLoopback && _service.Uri.Scheme == Uri.UriSchemeHttp
                ? SasProtocol.HttpsAndHttp : SasProtocol.Https,
            StartsOn = startsAt
        };
        return builder;
    }

    private Uri Sign(BlobSasBuilder builder, string container, string blobName)
    {
        var blob = _service.GetBlobContainerClient(container).GetBlobClient(blobName);
        if (_service.CanGenerateAccountSasUri)
        {
            return blob.GenerateSasUri(builder);
        }

        var key = _delegation.Get(builder.StartsOn, builder.ExpiresOn);
        var query = builder.ToSasQueryParameters(key, _service.AccountName).ToString();
        return new UriBuilder(blob.Uri) { Query = query }.Uri;
    }

    /// <summary>Caches the user delegation key. Refreshed when a request falls outside its validity window.</summary>
    private sealed class UserDelegationKeyCache
    {
        private readonly BlobServiceClient _service;
        private readonly object _gate = new();
        private UserDelegationKey? _key;

        public UserDelegationKeyCache(BlobServiceClient service) => _service = service;

        public UserDelegationKey Get(DateTimeOffset start, DateTimeOffset expiry)
        {
            lock (_gate)
            {
                if (_key is null || _key.SignedStartsOn > start || _key.SignedExpiresOn < expiry.AddMinutes(5))
                {
                    var now = DateTimeOffset.UtcNow;
                    var keyStart = start < now.AddMinutes(-5) ? start : now.AddMinutes(-5);
                    var keyExpiry = expiry.AddMinutes(5) > now.AddHours(6) ? expiry.AddMinutes(5) : now.AddHours(6);
                    _key = _service.GetUserDelegationKey(keyStart, keyExpiry, CancellationToken.None).Value;
                }

                return _key;
            }
        }
    }
}
