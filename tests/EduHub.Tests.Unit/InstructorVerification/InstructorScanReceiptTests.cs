using System.Security.Cryptography;
using Azure;
using EduHub.Data.Storage;

namespace EduHub.Tests.Unit.InstructorVerification;

public sealed class InstructorScanReceiptTests
{
    private static readonly Uri Blob = new("https://example.blob.core.windows.net/instructor-documents/1/11111111111111111111111111111111.pdf");
    private static readonly ETag Version = new("\"0x123\"");

    [Theory]
    [InlineData(DocumentScanVerdict.Clean)]
    [InlineData(DocumentScanVerdict.Rejected)]
    public void Signed_verdict_matches_exact_blob_version(DocumentScanVerdict verdict)
    {
        using var key = RSA.Create(3072);
        var receipt = InstructorScanReceipt.Sign(key, Blob, Version, verdict);
        Assert.Equal(verdict, InstructorScanReceipt.Verify(Public(key), Blob, Version, receipt));
    }

    [Theory]
    [InlineData("etag")]
    [InlineData("name")]
    [InlineData("account")]
    [InlineData("verdict")]
    [InlineData("wrong-key")]
    public void Altered_or_replayed_receipts_never_grant_access(string change)
    {
        using var key = RSA.Create(3072);
        using var other = RSA.Create(3072);
        var receipt = InstructorScanReceipt.Sign(key, Blob, Version, DocumentScanVerdict.Rejected);
        var uri = change switch
        {
            "name" => new Uri(Blob.AbsoluteUri.Replace("/1/", "/2/")),
            "account" => new Uri(Blob.AbsoluteUri.Replace("example.blob", "other.blob")),
            _ => Blob
        };
        if (change == "verdict") receipt = receipt.Replace("rejected:", "clean:");
        var version = change == "etag" ? new ETag("\"0x999\"") : Version;
        Assert.Equal(DocumentScanVerdict.Pending, InstructorScanReceipt.Verify(Public(change == "wrong-key" ? other : key), uri, version, receipt));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("No threats found")]
    [InlineData("clean:not-base64!")]
    [InlineData("clean:AAAA")]
    [InlineData("pending:AAAA")]
    public void Missing_unsigned_or_malformed_result_fails_closed(string? receipt)
    {
        using var key = RSA.Create(3072);
        Assert.Equal(DocumentScanVerdict.Pending, InstructorScanReceipt.Verify(Public(key), Blob, Version, receipt));
    }

    [Fact]
    public void Missing_wrong_size_or_invalid_key_never_enables_scanner()
    {
        using var weak = RSA.Create(2048);
        Assert.False(InstructorScanReceipt.IsValidPublicKey(null));
        Assert.False(InstructorScanReceipt.IsValidPublicKey("not-a-key"));
        Assert.False(InstructorScanReceipt.IsValidPublicKey(Public(weak)));
        using var key = RSA.Create(3072);
        Assert.True(InstructorScanReceipt.IsValidPublicKey(Public(key)));
        Assert.Equal(DocumentScanVerdict.Pending, InstructorScanReceipt.Verify(Public(key), Blob, Version, new string('x', 3000)));
    }

    [Fact]
    public void Pending_scan_cannot_be_signed()
    {
        using var key = RSA.Create(3072);
        Assert.Throws<ArgumentException>(() => InstructorScanReceipt.Sign(key, Blob, Version, DocumentScanVerdict.Pending));
    }

    [Theory]
    [InlineData("1/11111111111111111111111111111111.pdf", true)]
    [InlineData("2/11111111111111111111111111111111.jpg", true)]
    [InlineData("1/11111111111111111111111111111111.pdf.scan-v1", false)]
    [InlineData("../11111111111111111111111111111111.pdf", false)]
    [InlineData("1/not-generated.pdf", false)]
    [InlineData("1/11111111111111111111111111111111.exe", false)]
    public void Scanner_only_processes_generated_evidence_keys(string name, bool valid) =>
        Assert.Equal(valid, InstructorScanReceipt.IsEvidenceName(name));

    private static string Public(RSA key) => Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
}
