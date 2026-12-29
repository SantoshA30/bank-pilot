using System.Security.Cryptography;
using BankPilot.Common;
using BankPilot.Loan.Dto;
using BankPilot.Loan.Entity;
using BankPilot.Loan.Repository;

namespace BankPilot.Loan.Service;

public class LoanProductServiceImpl(ILoanProductRepository loanProductRepository) : ILoanProductService
{
    public List<LoanProductResponse> ListProducts(LoanCategory? category)
    {
        var products = category is null
            ? loanProductRepository.FindAllByOrderByProductIdAsc()
            : loanProductRepository.FindByCategoryOrderByProductIdAsc(category.Value);
        return products.Select(LoanProductMapper.ToResponse).ToList();
    }
}

/// <summary>Deterministic demo validator: an empty file is invalid, a salary slip whose file name contains "mismatch" needs review, everything else is valid.</summary>
public class MockDocumentValidator : IDocumentValidator
{
    public DocumentValidationResult Validate(DocumentType type, string fileName, long sizeBytes)
    {
        if (sizeBytes == 0)
        {
            return new DocumentValidationResult(ValidationStatus.INVALID, ["The uploaded file is empty."]);
        }

        if (type == DocumentType.SALARY_SLIP && fileName.ToLowerInvariant().Contains("mismatch"))
        {
            return new DocumentValidationResult(ValidationStatus.NEEDS_REVIEW,
                ["Income on payslip (85000) does not match bank statement credits (62000)."]);
        }

        return new DocumentValidationResult(ValidationStatus.VALID, []);
    }
}

public class RandomLoanAccountNumberGenerator(TimeProvider clock, Func<int, int>? nextInt = null)
    : ILoanAccountNumberGenerator
{
    private const int SuffixBound = 1_000_000;

    private readonly Func<int, int> _nextInt = nextInt ?? RandomNumberGenerator.GetInt32;

    public string Generate() =>
        $"LN-{clock.GetLocalNow().Year}-{_nextInt(SuffixBound):D6}";
}

/// <summary>Seeds the demo loan product catalogue at start-up; does nothing when products already exist.</summary>
public class LoanProductSeeder(ILoanProductRepository loanProductRepository) : IDataSeeder
{
    public void Seed()
    {
        if (loanProductRepository.Count() > 0)
        {
            return;
        }

        loanProductRepository.SaveAll(
        [
            Product("PL-001", "BankPilot Personal Loan", LoanCategory.PERSONAL, "50000", "2000000", "10.5",
                "14.5", "1.5", "No charges after 6 months", false, "25000",
                DocumentType.ID_PROOF, DocumentType.ADDRESS_PROOF, DocumentType.SALARY_SLIP,
                DocumentType.BANK_STATEMENT),
            Product("HL-001", "BankPilot Home Loan", LoanCategory.HOME, "500000", "50000000", "8.5", "10.5",
                "0.5", "No prepayment charges on floating rate", true, "40000",
                DocumentType.ID_PROOF, DocumentType.ADDRESS_PROOF, DocumentType.SALARY_SLIP,
                DocumentType.BANK_STATEMENT, DocumentType.OTHER),
            Product("BL-001", "BankPilot Business Loan", LoanCategory.BUSINESS, "200000", "10000000", "11",
                "16", "2", "2% of the prepaid amount in the first year", false, "50000",
                DocumentType.ID_PROOF, DocumentType.ADDRESS_PROOF, DocumentType.BANK_STATEMENT,
                DocumentType.OTHER),
            Product("VL-001", "BankPilot Vehicle Loan", LoanCategory.VEHICLE, "100000", "3000000", "9",
                "12.5", "1", "No charges after 12 months", false, "30000",
                DocumentType.ID_PROOF, DocumentType.ADDRESS_PROOF, DocumentType.SALARY_SLIP),
            Product("EL-001", "BankPilot Education Loan", LoanCategory.EDUCATION, "100000", "5000000", "9.5",
                "13", "0.75", "No prepayment charges", false, "20000",
                DocumentType.ID_PROOF, DocumentType.ADDRESS_PROOF, DocumentType.OTHER)
        ]);
    }

    // Amounts are kept at scale 2 like the DECIMAL(15,2)/(5,2) columns they were stored in.
    private static LoanProduct Product(string id, string name, LoanCategory category, string minAmount,
        string maxAmount, string rateFrom, string rateTo, string feePercent, string prepaymentTerms,
        bool collateralRequired, string minMonthlyIncome, params DocumentType[] requiredDocuments) => new()
    {
        ProductId = id,
        Name = name,
        Category = category,
        MinAmount = Money(minAmount),
        MaxAmount = Money(maxAmount),
        InterestRateFrom = Money(rateFrom),
        InterestRateTo = Money(rateTo),
        ProcessingFeePercent = Money(feePercent),
        PrepaymentTerms = prepaymentTerms,
        CollateralRequired = collateralRequired,
        MinMonthlyIncome = Money(minMonthlyIncome),
        RequiredDocuments = [.. requiredDocuments]
    };

    private static decimal Money(string value) =>
        LoanNumbers.Scale2(decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture));
}
