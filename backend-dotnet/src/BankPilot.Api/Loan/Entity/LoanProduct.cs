namespace BankPilot.Loan.Entity;

public class LoanProduct
{
    public string ProductId { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public LoanCategory Category { get; set; }

    public decimal MinAmount { get; set; }

    public decimal MaxAmount { get; set; }

    public decimal InterestRateFrom { get; set; }

    public decimal InterestRateTo { get; set; }

    public decimal ProcessingFeePercent { get; set; }

    public string PrepaymentTerms { get; set; } = string.Empty;

    public bool CollateralRequired { get; set; }

    public decimal MinMonthlyIncome { get; set; }

    public List<DocumentType> RequiredDocuments { get; set; } = [];
}
