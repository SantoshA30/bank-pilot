using BankPilot.Loan.Dto;
using BankPilot.Loan.Entity;

namespace BankPilot.Loan.Service;

public record DocumentValidationResult
{
    public DocumentValidationResult(ValidationStatus status, IEnumerable<string> issues)
    {
        Status = status;
        Issues = issues.ToList().AsReadOnly();
    }

    public ValidationStatus Status { get; }

    public IReadOnlyList<string> Issues { get; }

    public virtual bool Equals(DocumentValidationResult? other) =>
        other is not null && Status == other.Status && Issues.SequenceEqual(other.Issues);

    public override int GetHashCode() => HashCode.Combine(Status, Issues.Count);
}

/// <summary>Extension point for document validation; the status API is expected to apply its result later.</summary>
public interface IDocumentValidator
{
    DocumentValidationResult Validate(DocumentType type, string fileName, long sizeBytes);
}

public interface ILoanAccountNumberGenerator
{
    /// <summary>Produces a candidate loan account number in the form LN-yyyy-nnnnnn; uniqueness is checked by the caller.</summary>
    string Generate();
}

public interface ILoanApplicationService
{
    /// <summary>Creates a DRAFT application for an existing profile and product.</summary>
    LoanApplicationResponse CreateApplication(CreateLoanApplicationRequest request);

    /// <summary>Moves a DRAFT application to SUBMITTED once every required document type has been uploaded.</summary>
    LoanApplicationResponse Submit(Guid applicationId);

    /// <summary>
    /// Service-level hook (no HTTP endpoint): moves the application one step along SUBMITTED, UNDER_REVIEW,
    /// APPROVED, DISBURSED. On DISBURSED a unique loan account number is set and the loan is linked to the
    /// customer profile in the same transaction.
    /// </summary>
    LoanApplicationResponse AdvanceStatus(Guid applicationId);

    /// <summary>Service-level hook (no HTTP endpoint): rejects an application that is UNDER_REVIEW.</summary>
    LoanApplicationResponse Reject(Guid applicationId);
}

public interface ILoanDocumentService
{
    /// <summary>Records an uploaded document against an application with validation status PENDING.</summary>
    DocumentResponse Upload(Guid applicationId, DocumentType documentType, IFormFile file);
}

public interface ILoanNeedAnalysisService
{
    /// <summary>Suggests a loan category, product, required documents and likely eligibility, with reasons.</summary>
    NeedAnalysisResponse Analyze(AnalyzeNeedRequest request);
}

public interface ILoanProductService
{
    /// <summary>Lists the loan products, optionally restricted to one category (a null category means no filter).</summary>
    List<LoanProductResponse> ListProducts(LoanCategory? category);
}

internal static class LoanProductMapper
{
    public static LoanProductResponse ToResponse(LoanProduct product) => new(
        product.ProductId, product.Name, product.Category, product.MinAmount, product.MaxAmount,
        product.InterestRateFrom, product.InterestRateTo, product.ProcessingFeePercent, product.PrepaymentTerms,
        product.CollateralRequired, product.MinMonthlyIncome, [.. product.RequiredDocuments]);
}
