using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BankPilot.Loan.Entity;

namespace BankPilot.Loan.Dto;

public enum EligibilityLevel
{
    LIKELY_ELIGIBLE,
    MAYBE_ELIGIBLE,
    NOT_ELIGIBLE
}

/// <summary>Free-text need plus optional income and amount. Documents are uploaded later, against an application.</summary>
public record AnalyzeNeedRequest(
    [Required(ErrorMessage = "profileId is mandatory")]
    Guid? ProfileId,
    [Required(ErrorMessage = "description is mandatory")]
    [MaxLength(2000, ErrorMessage = "description must be at most 2000 characters")]
    string? Description,
    [PositiveNumber(ErrorMessage = "monthlyIncome must be positive")]
    [MaxDigits(13, 2, ErrorMessage = "monthlyIncome must have at most 13 integer digits and 2 decimals")]
    [property: JsonConverter(typeof(LoanDecimalConverter))]
    decimal? MonthlyIncome,
    [PositiveNumber(ErrorMessage = "requestedAmount must be positive")]
    [MaxDigits(13, 2, ErrorMessage = "requestedAmount must have at most 13 integer digits and 2 decimals")]
    [property: JsonConverter(typeof(LoanDecimalConverter))]
    decimal? RequestedAmount)
{
    /// <summary>Excludes the free-text description and income so personal data never reaches logs.</summary>
    public override string ToString() => $"AnalyzeNeedRequest[profileId={ProfileId}]";
}

public record CreateLoanApplicationRequest(
    [Required(ErrorMessage = "profileId is mandatory")]
    Guid? ProfileId,
    [Required(ErrorMessage = "productId is mandatory")]
    [MaxLength(255, ErrorMessage = "productId must be at most 255 characters")]
    string? ProductId,
    [Required(ErrorMessage = "requestedAmount is mandatory")]
    [PositiveNumber(ErrorMessage = "requestedAmount must be positive")]
    [MaxDigits(13, 2, ErrorMessage = "requestedAmount must have at most 13 integer digits and 2 decimals")]
    [property: JsonConverter(typeof(LoanDecimalConverter))]
    decimal? RequestedAmount,
    [Required(ErrorMessage = "tenureMonths is mandatory")]
    [PositiveNumber(ErrorMessage = "tenureMonths must be positive")]
    int? TenureMonths,
    [MaxLength(255, ErrorMessage = "purpose must be at most 255 characters")]
    string? Purpose);

public record DocumentResponse(
    Guid DocumentId,
    Guid ApplicationId,
    DocumentType DocumentType,
    string FileName,
    ValidationStatus ValidationStatus,
    DateTime UploadedAt);

public record EstimatedOffer(decimal Amount, decimal InterestRate, int TenureMonths, decimal Emi);

public record LoanApplicationResponse(
    Guid ApplicationId,
    Guid ProfileId,
    string ProductId,
    decimal RequestedAmount,
    int TenureMonths,
    string? Purpose,
    ApplicationStatus Status,
    string? LoanAccountNumber,
    List<DocumentType> RequiredDocuments,
    DateTime CreatedAt);

public record LoanProductResponse(
    string ProductId,
    string Name,
    LoanCategory Category,
    decimal MinAmount,
    decimal MaxAmount,
    decimal InterestRateFrom,
    decimal InterestRateTo,
    decimal ProcessingFeePercent,
    string PrepaymentTerms,
    bool CollateralRequired,
    decimal MinMonthlyIncome,
    List<DocumentType> RequiredDocuments);

public record NeedAnalysisResponse(
    LoanCategory SuggestedCategory,
    LoanProductResponse SuggestedProduct,
    List<DocumentType> RequiredDocuments,
    EligibilityLevel Eligibility,
    EstimatedOffer EstimatedOffer,
    List<string> Reasons);
