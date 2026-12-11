using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using EduHub.Data.Entities;
using Microsoft.Extensions.Configuration;

namespace EduHub.Data.Storage;

public enum DocumentScanVerdict { Pending, Clean, Rejected }

/// <summary>Private evidence only. No SAS, no client-provided blob names, no public URLs.</summary>
public interface IInstructorDocumentStorage
{
    bool ScanConfigured { get; }
    Task UploadAsync(InstructorDocument document, byte[] content, CancellationToken ct = default);
    Task<DocumentScanVerdict> GetScanVerdictAsync(InstructorDocument document, CancellationToken ct = default);
    Task<byte[]> DownloadCleanAsync(InstructorDocument document, CancellationToken ct = default);
    Task DeleteAsync(InstructorDocument document, CancellationToken ct = default);
}

public sealed class AzureInstructorDocumentStorage(BlobServiceClient service, IConfiguration configuration) : IInstructorDocumentStorage
{
    // Deliberately separate from media containers and not configurable to a public/media container.
    public const string ContainerName = "instructor-documents";
    private string? PublicKey => configuration[InstructorScanReceipt.PublicKeySetting];
    public bool ScanConfigured => InstructorScanReceipt.IsValidPublicKey(PublicKey);

    public async Task UploadAsync(InstructorDocument document, byte[] content, CancellationToken ct = default)
    {
        if (content.LongLength != document.SizeBytes || content.LongLength is <= 0 or > InstructorDocument.MaxBytes)
            throw new InvalidOperationException("Invalid evidence length.");
        var blob = await PrivateBlobAsync(document, ct);
        using var stream = new MemoryStream(content, writable: false);
        await blob.UploadAsync(stream, new BlobUploadOptions
        {
            Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All },
            HttpHeaders = new BlobHttpHeaders { ContentType = document.ContentType,
                ContentDisposition = "attachment", CacheControl = "private, no-store" }
        }, ct);
    }

    public async Task<DocumentScanVerdict> GetScanVerdictAsync(InstructorDocument document, CancellationToken ct = default)
    {
        var blob = await PrivateBlobAsync(document, ct);
        try
        {
            var props = (await blob.GetPropertiesAsync(cancellationToken: ct)).Value;
            EnsureExpectedProperties(document, props);
            var container = service.GetBlobContainerClient(ContainerName);
            var verdict = await InstructorScanReceipt.ReadAsync(container, blob, props.ETag, PublicKey, ct);
            await blob.GetPropertiesAsync(new BlobRequestConditions { IfMatch = props.ETag }, ct);
            return verdict;
        }
        catch (RequestFailedException ex) when (ex.Status is 404 or 412)
        {
            return DocumentScanVerdict.Pending;
        }
    }

    public async Task<byte[]> DownloadCleanAsync(InstructorDocument document, CancellationToken ct = default)
    {
        var blob = await PrivateBlobAsync(document, ct);
        var props = (await blob.GetPropertiesAsync(cancellationToken: ct)).Value;
        EnsureExpectedProperties(document, props);
        // Verify a signed receipt for the exact version that will be downloaded.
        var container = service.GetBlobContainerClient(ContainerName);
        if (await InstructorScanReceipt.ReadAsync(container, blob, props.ETag, PublicKey, ct) != DocumentScanVerdict.Clean)
            throw new RequestFailedException(404, "No current clean scan receipt.");
        var result = await blob.DownloadContentAsync(new BlobDownloadOptions
        {
            Conditions = new BlobRequestConditions { IfMatch = props.ETag }
        }, ct);
        var content = result.Value.Content.ToArray();
        if (content.LongLength != document.SizeBytes) throw new InvalidOperationException("Evidence length changed.");
        return content;
    }

    public async Task DeleteAsync(InstructorDocument document, CancellationToken ct = default)
    {
        var blob = await PrivateBlobAsync(document, ct);
        await blob.DeleteIfExistsAsync(DeleteSnapshotsOption.IncludeSnapshots, cancellationToken: ct);
        await service.GetBlobContainerClient(ContainerName).GetBlobClient(blob.Name + InstructorScanReceipt.Suffix)
            .DeleteIfExistsAsync(DeleteSnapshotsOption.IncludeSnapshots, cancellationToken: ct);
    }

    private async Task<BlobClient> PrivateBlobAsync(InstructorDocument document, CancellationToken ct)
    {
        // Validate generated key shape even when reading persisted metadata.
        var prefix = $"{document.ApplicationId}/";
        var extension = document.ContentType switch
        {
            "application/pdf" => ".pdf", "image/jpeg" => ".jpg", "image/png" => ".png",
            _ => throw new InvalidOperationException("Invalid evidence content type.")
        };
        var name = document.BlobName;
        if (!name.StartsWith(prefix, StringComparison.Ordinal) || !name.EndsWith(extension, StringComparison.Ordinal) ||
            name.Length != prefix.Length + 32 + extension.Length ||
            !Guid.TryParseExact(name.Substring(prefix.Length, 32), "N", out _))
            throw new InvalidOperationException("Invalid evidence storage key.");
        if (service.Uri.Scheme != Uri.UriSchemeHttps && !service.Uri.IsLoopback)
            throw new InvalidOperationException("Evidence storage requires HTTPS.");
        var container = service.GetBlobContainerClient(ContainerName);
        // Provision manually. Never silently create a container or change its ACL.
        var properties = await container.GetPropertiesAsync(cancellationToken: ct);
        if (properties.Value.PublicAccess != PublicAccessType.None)
            throw new InvalidOperationException("Instructor evidence container must be private.");
        return container.GetBlobClient(name);
    }

    private static void EnsureExpectedProperties(InstructorDocument document, BlobProperties props)
    {
        if (props.ContentLength != document.SizeBytes || props.ContentLength is <= 0 or > InstructorDocument.MaxBytes ||
            !string.Equals(props.ContentType, document.ContentType, StringComparison.Ordinal))
            throw new InvalidOperationException("Stored evidence does not match its metadata.");
    }
}
