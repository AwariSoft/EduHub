using System.Security.Cryptography;
using System.Text;
using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

namespace EduHub.Data.Storage;

/// <summary>Only the offline scanner holds the signing key. A receipt binds a verdict to one storage URI and ETag.</summary>
public static class InstructorScanReceipt
{
    public const string Suffix = ".scan-v1";
    public const int MaxReceiptBytes = 2048;
    public const string PublicKeySetting = "InstructorDocuments:ScanPublicKey";

    public static bool IsEvidenceName(string name)
    {
        var parts = name.Split('/');
        if (parts.Length != 2 || !int.TryParse(parts[0], out var id) || id <= 0 || parts[0] != id.ToString(System.Globalization.CultureInfo.InvariantCulture)) return false;
        var ext = Path.GetExtension(parts[1]);
        return (ext is ".pdf" or ".jpg" or ".png") && parts[1].Length == 32 + ext.Length &&
            Guid.TryParseExact(parts[1][..32], "N", out _);
    }

    public static bool IsValidPublicKey(string? encoded)
    {
        if (string.IsNullOrWhiteSpace(encoded) || encoded.Length > 4096) return false;
        try { using var rsa = RSA.Create(); var bytes = Convert.FromBase64String(encoded);
            rsa.ImportSubjectPublicKeyInfo(bytes, out var read); return read == bytes.Length && rsa.KeySize >= 3072 && rsa.KeySize <= 4096; }
        catch (Exception ex) when (ex is CryptographicException or FormatException or ArgumentException) { return false; }
    }

    public static string Sign(RSA key, Uri uri, ETag etag, DocumentScanVerdict verdict)
    {
        var label = verdict switch { DocumentScanVerdict.Clean => "clean", DocumentScanVerdict.Rejected => "rejected", _ => throw new ArgumentException("Cannot sign a pending scan.") };
        if (key.KeySize is < 3072 or > 4096) throw new ArgumentException("Use a 3072- or 4096-bit signing key.");
        return label + ":" + Convert.ToBase64String(key.SignData(Payload(uri, etag, label), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    public static DocumentScanVerdict Verify(string? publicKey, Uri uri, ETag etag, string? receipt)
    {
        if (!IsValidPublicKey(publicKey) || string.IsNullOrEmpty(receipt) || receipt.Length > MaxReceiptBytes) return DocumentScanVerdict.Pending;
        var parts = receipt.Split(':');
        if (parts.Length != 2 || parts[0] is not ("clean" or "rejected")) return DocumentScanVerdict.Pending;
        try
        {
            using var rsa = RSA.Create();
            rsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey!), out _);
            if (!rsa.VerifyData(Payload(uri, etag, parts[0]), Convert.FromBase64String(parts[1]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                return DocumentScanVerdict.Pending;
            return parts[0] == "clean" ? DocumentScanVerdict.Clean : DocumentScanVerdict.Rejected;
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or ArgumentException) { return DocumentScanVerdict.Pending; }
    }

    public static async Task<DocumentScanVerdict> ReadAsync(BlobContainerClient container, BlobClient evidence,
        ETag etag, string? publicKey, CancellationToken ct = default)
    {
        if (!IsValidPublicKey(publicKey)) return DocumentScanVerdict.Pending;
        var receipt = container.GetBlobClient(evidence.Name + Suffix);
        try
        {
            var properties = (await receipt.GetPropertiesAsync(cancellationToken: ct)).Value;
            if (properties.ContentLength is <= 0 or > MaxReceiptBytes) return DocumentScanVerdict.Pending;
            var result = await receipt.DownloadContentAsync(new BlobDownloadOptions
            { Conditions = new BlobRequestConditions { IfMatch = properties.ETag } }, ct);
            return Verify(publicKey, evidence.Uri, etag, result.Value.Content.ToString());
        }
        catch (RequestFailedException ex) when (ex.Status is 404 or 412) { return DocumentScanVerdict.Pending; }
    }

    private static byte[] Payload(Uri uri, ETag etag, string verdict) => Encoding.UTF8.GetBytes(
        $"EduHub-instructor-scan-v1\n{uri.GetLeftPart(UriPartial.Path)}\n{etag}\n{verdict}");
}
