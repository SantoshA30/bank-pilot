namespace BankPilot.Loan.Entity;

public class LoanApplication
{
    public Guid ApplicationId { get; set; }

    /// <summary>Plain column: the loan capability does not link to profile entities.</summary>
    public Guid ProfileId { get; set; }

    public string ProductId { get; set; } = string.Empty;

    public decimal RequestedAmount { get; set; }

    public int TenureMonths { get; set; }

    public string? Purpose { get; set; }

    public ApplicationStatus Status { get; set; } = ApplicationStatus.DRAFT;

    public ApplicationPriority Priority { get; set; } = ApplicationPriority.NORMAL;

    public string? LoanAccountNumber { get; set; }

    /// <summary>Snapshot of the product required documents taken when the application is created.</summary>
    public List<DocumentType> RequiredDocuments { get; set; } = [];

    public DateTime CreatedAt { get; set; }

    /// <summary>Time of the last change; nullable for rows written before it existed (fall back to CreatedAt).</summary>
    public DateTime? UpdatedAt { get; set; }

    /// <summary>Guards against lost updates when two requests change the same application concurrently.</summary>
    public int Version { get; set; }
}
