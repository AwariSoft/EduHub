using EduHub.Data.Entities;
using EduHub.Data.Storage;
using EduHub.Services.InstructorVerification;

namespace EduHub.Tests.Unit.InstructorVerification;

public sealed class InstructorDocumentValidationTests
{
    [Fact]
    public void Pdf_resume_matches_signature()
    {
        Assert.Equal("application/pdf", InstructorDocumentValidation.Validate(InstructorDocumentType.Resume, "CV.PDF", "%PDF-1.7\n"u8));
    }

    [Theory]
    [InlineData("cv.exe")]
    [InlineData("../cv.pdf")]
    [InlineData("a\\cv.pdf")]
    [InlineData("cv.pdf ")]
    [InlineData("cv\u202E.pdf")]
    public void Rejects_unsafe_or_unsupported_names(string name)
    {
        Assert.Throws<ArgumentException>(() => InstructorDocumentValidation.Validate(InstructorDocumentType.Resume, name, "%PDF-1.7\n"u8));
    }

    [Fact]
    public void Rejects_spoofed_signature_and_image_resume()
    {
        Assert.Throws<ArgumentException>(() => InstructorDocumentValidation.Validate(InstructorDocumentType.Resume, "cv.pdf", "not a PDF"u8));
        byte[] jpeg = [0xff, 0xd8, 0xff, 0x01, 0xff, 0xd9];
        Assert.Equal("image/jpeg", InstructorDocumentValidation.Validate(InstructorDocumentType.Certificate, "cert.jpg", jpeg));
        Assert.Throws<ArgumentException>(() => InstructorDocumentValidation.Validate(InstructorDocumentType.Resume, "cv.jpg", jpeg));
    }

    [Fact]
    public async Task Bounded_reader_rejects_oversize_and_empty_payloads()
    {
        using var big = new MemoryStream(new byte[(int)InstructorDocument.MaxBytes + 1]);
        using var empty = new MemoryStream();
        using var exact = new MemoryStream(new byte[(int)InstructorDocument.MaxBytes]);
        await Assert.ThrowsAsync<ArgumentException>(() => InstructorDocumentValidation.ReadBoundedAsync(big));
        await Assert.ThrowsAsync<ArgumentException>(() => InstructorDocumentValidation.ReadBoundedAsync(empty));
        Assert.Equal(InstructorDocument.MaxBytes, (await InstructorDocumentValidation.ReadBoundedAsync(exact)).LongLength);
    }

    [Theory]
    [InlineData("No threats found", DocumentScanVerdict.Clean)]
    [InlineData("Malicious", DocumentScanVerdict.Rejected)]
    [InlineData("Not scanned", DocumentScanVerdict.Pending)]
    [InlineData("Error", DocumentScanVerdict.Pending)]
    [InlineData(null, DocumentScanVerdict.Pending)]
    [InlineData("unknown", DocumentScanVerdict.Pending)]
    public void Defender_scan_tag_mapping_fails_closed(string? value, DocumentScanVerdict expected)
    {
        Assert.Equal(expected, AzureInstructorDocumentStorage.InterpretScanTag(value));
    }
}
