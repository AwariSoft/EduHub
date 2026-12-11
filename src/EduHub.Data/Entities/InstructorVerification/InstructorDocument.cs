namespace EduHub.Data.Entities;

public enum InstructorDocumentType { Resume = 0, Certificate = 1 }
public enum InstructorDocumentScanStatus { PendingScan = 0, Clean = 1, Rejected = 2 }

/// <summary>Private blob metadata only. A storage/scanning service must validate the actual file in 04C.</summary>
public sealed class InstructorDocument
{
    public const long MaxBytes = 5 * 1024 * 1024;
    private InstructorDocument() { }
    public int Id { get; private set; }
    public int ApplicationId { get; private set; }
    public InstructorDocumentType DocumentType { get; private set; }
    public string BlobName { get; private set; } = "";
    public string OriginalFileName { get; private set; } = "";
    public string ContentType { get; private set; } = "";
    public long SizeBytes { get; private set; }
    public InstructorDocumentScanStatus ScanStatus { get; private set; }
    public DateTime UploadedAtUtc { get; private set; }
    public DateTime? ScannedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public static InstructorDocument Create(InstructorApplication application, InstructorDocumentType type,
        string originalFileName, string contentType, long sizeBytes, DateTime now)
    {
        application.EnsureDraft();
        InstructorApplication.RequireUtc(now);
        if (application.Id <= 0 || now < application.CreatedAtUtc || sizeBytes is <= 0 or > MaxBytes || !Enum.IsDefined(type))
            throw new ArgumentException("Invalid document metadata.");
        var extension = contentType switch
        {
            "application/pdf" => ".pdf",
            "image/jpeg" when type == InstructorDocumentType.Certificate => ".jpg",
            "image/png" when type == InstructorDocumentType.Certificate => ".png",
            _ => throw new ArgumentException("Unsupported document type.")
        };
        var name = InstructorApplication.Bounded(originalFileName, 255);
        if (name.Length == 0 || name.Contains('/') || name.Contains('\\') || name.Any(char.IsControl))
            throw new ArgumentException("Invalid original filename.");
        return new InstructorDocument { ApplicationId = application.Id, DocumentType = type,
            OriginalFileName = name, ContentType = contentType, SizeBytes = sizeBytes,
            BlobName = $"{application.Id}/{Guid.NewGuid():N}{extension}", UploadedAtUtc = now,
            ScanStatus = InstructorDocumentScanStatus.PendingScan };
    }

    // Only the trusted scanning service may call this; not a client-supplied verdict.
    public void RecordScanResult(bool clean, DateTime now)
    {
        InstructorApplication.RequireUtc(now);
        if (now < UploadedAtUtc || ScanStatus != InstructorDocumentScanStatus.PendingScan)
            throw new InvalidOperationException("Invalid scan transition.");
        ScanStatus = clean ? InstructorDocumentScanStatus.Clean : InstructorDocumentScanStatus.Rejected;
        ScannedAtUtc = now;
    }
    public void InvalidateCleanScan(DateTime now, bool rejected)
    {
        InstructorApplication.RequireUtc(now);
        if (ScanStatus != InstructorDocumentScanStatus.Clean || now < UploadedAtUtc)
            throw new InvalidOperationException("Invalid scan transition.");
        ScanStatus = rejected ? InstructorDocumentScanStatus.Rejected : InstructorDocumentScanStatus.PendingScan;
        ScannedAtUtc = rejected ? now : null;
    }
}
