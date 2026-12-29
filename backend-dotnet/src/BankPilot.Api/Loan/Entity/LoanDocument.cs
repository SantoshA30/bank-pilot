namespace BankPilot.Loan.Entity;

/// <summary>Metadata of an uploaded document; the file content itself is deliberately not stored.</summary>
public class LoanDocument
{
    public Guid DocumentId { get; set; }

    public Guid ApplicationId { get; set; }

    public DocumentType DocumentType { get; set; }

    public string FileName { get; set; } = string.Empty;

    public string? ContentType { get; set; }

    public long SizeBytes { get; set; }

    public ValidationStatus ValidationStatus { get; set; } = ValidationStatus.PENDING;

    public List<string> Issues { get; set; } = [];

    public DateTime UploadedAt { get; set; }
}
