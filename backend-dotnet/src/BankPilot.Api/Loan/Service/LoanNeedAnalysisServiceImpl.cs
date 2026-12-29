using System.Globalization;
using System.Text.RegularExpressions;
using BankPilot.Loan.Dto;
using BankPilot.Loan.Entity;
using BankPilot.Loan.Repository;

namespace BankPilot.Loan.Service;

/// <summary>
/// Deterministic mock of the AI need analysis (demo only). The same request always gives the same answer.
///
/// Category: the description is lower-cased and the first matching rule wins, in this order: vehicle, education,
/// business, personal spending (renovation, repair, wedding, medical, travel), home purchase. Anything else is
/// PERSONAL. The personal-spending rule precedes the home rule so "home renovation" is a personal loan.
///
/// Product: the first product (by id) of the category; if the category has none, PERSONAL is used.
///
/// Eligibility: income or amount missing is MAYBE; income below the product minimum is NOT; amount above the
/// product maximum is NOT; amount below the product minimum is MAYBE; income below 1.5 times the minimum is MAYBE;
/// otherwise LIKELY.
///
/// Offer: amount is the requested amount clamped to the product range (the minimum when absent); rate is the
/// lower slab bound for LIKELY, the midpoint for MAYBE and the upper bound for NOT; tenure is fixed at 36 months;
/// the EMI uses the reducing balance formula. The analysis never reads the customer profile.
/// </summary>
public class LoanNeedAnalysisServiceImpl(ILoanProductRepository loanProductRepository) : ILoanNeedAnalysisService
{
    public const int OfferTenureMonths = 36;

    private static readonly decimal BorderlineFactor = 1.5m;

    private sealed record CategoryRule(Regex Pattern, LoanCategory Category, string Reason);

    private static readonly List<CategoryRule> Rules =
    [
        new(new Regex(@"\b(vehicle|car|bike|motorcycle|scooter)s?\b", RegexOptions.CultureInvariant),
            LoanCategory.VEHICLE, "Need described as a vehicle purchase maps to a vehicle loan."),
        new(new Regex(@"\b(education|study|studies|tuition|college|university)\b", RegexOptions.CultureInvariant),
            LoanCategory.EDUCATION, "Need described as education expenses maps to an education loan."),
        new(new Regex(@"\b(business|shop|startup|start-up)\b", RegexOptions.CultureInvariant),
            LoanCategory.BUSINESS, "Need described as a business requirement maps to a business loan."),
        new(new Regex(@"\b(renovation|renovate|repair|repairs|wedding|medical|travel)\b", RegexOptions.CultureInvariant),
            LoanCategory.PERSONAL,
            "Need described as renovation or personal spending maps to a personal loan without collateral."),
        new(new Regex(@"\b(house|flat|apartment|home purchase|buy a home|buying a home|purchase a home)\b",
                RegexOptions.CultureInvariant),
            LoanCategory.HOME, "Need described as a home purchase maps to a home loan.")
    ];

    private const string DefaultReason =
        "Need does not match a specific category, so a general-purpose personal loan is suggested.";

    public NeedAnalysisResponse Analyze(AnalyzeNeedRequest request)
    {
        var reasons = new List<string>();
        var category = Categorize(request.Description!, reasons);
        var product = FindProduct(category);
        if (product is null)
        {
            reasons.Add("No " + Label(category) + " product is available, so a personal loan is suggested instead.");
            category = LoanCategory.PERSONAL;
            product = FindProduct(category) ?? throw new InvalidOperationException("No loan products are configured");
        }

        var income = request.MonthlyIncome;
        var amount = request.RequestedAmount;
        var eligibility = Eligibility(product, income, amount);
        reasons.Add(IncomeReason(product, income));
        reasons.Add(AmountReason(product, amount));
        if (eligibility == EligibilityLevel.MAYBE_ELIGIBLE && income is not null && amount is not null
            && income >= product.MinMonthlyIncome && amount >= product.MinAmount)
        {
            reasons.Add("Income is close to the product minimum, so a bank review is recommended.");
        }

        return new NeedAnalysisResponse(category, LoanProductMapper.ToResponse(product),
            [.. product.RequiredDocuments], eligibility, Offer(product, amount, eligibility), [.. reasons]);
    }

    private static LoanCategory Categorize(string description, List<string> reasons)
    {
        var text = description.ToLowerInvariant();
        foreach (var rule in Rules)
        {
            if (rule.Pattern.IsMatch(text))
            {
                reasons.Add(rule.Reason);
                return rule.Category;
            }
        }

        reasons.Add(DefaultReason);
        return LoanCategory.PERSONAL;
    }

    private LoanProduct? FindProduct(LoanCategory category) =>
        loanProductRepository.FindByCategoryOrderByProductIdAsc(category).FirstOrDefault();

    private static EligibilityLevel Eligibility(LoanProduct product, decimal? income, decimal? amount)
    {
        if (income is null || amount is null)
        {
            return EligibilityLevel.MAYBE_ELIGIBLE;
        }

        if (income < product.MinMonthlyIncome || amount > product.MaxAmount)
        {
            return EligibilityLevel.NOT_ELIGIBLE;
        }

        if (amount < product.MinAmount || income < product.MinMonthlyIncome * BorderlineFactor)
        {
            return EligibilityLevel.MAYBE_ELIGIBLE;
        }

        return EligibilityLevel.LIKELY_ELIGIBLE;
    }

    private static string IncomeReason(LoanProduct product, decimal? income)
    {
        var minimum = product.MinMonthlyIncome;
        if (income is null)
        {
            return "Monthly income was not provided, so eligibility against the product minimum of "
                + Plain(minimum) + " cannot be confirmed.";
        }

        int comparison = income.Value.CompareTo(minimum);
        if (comparison > 0)
        {
            return "Monthly income of " + Plain(income.Value) + " exceeds product minimum of " + Plain(minimum) + ".";
        }

        if (comparison == 0)
        {
            return "Monthly income of " + Plain(income.Value) + " equals product minimum of " + Plain(minimum) + ".";
        }

        return "Monthly income of " + Plain(income.Value) + " is below product minimum of " + Plain(minimum) + ".";
    }

    private static string AmountReason(LoanProduct product, decimal? amount)
    {
        if (amount is null)
        {
            return "No requested amount was provided, so the offer starts from the product minimum of "
                + Plain(product.MinAmount) + ".";
        }

        if (amount > product.MaxAmount)
        {
            return "Requested amount of " + Plain(amount.Value) + " is above the product maximum of "
                + Plain(product.MaxAmount) + ", so the offer is capped.";
        }

        if (amount < product.MinAmount)
        {
            return "Requested amount of " + Plain(amount.Value) + " is below the product minimum of "
                + Plain(product.MinAmount) + ", so the offer starts from the minimum.";
        }

        return "Requested amount of " + Plain(amount.Value) + " is within the product range of "
            + Plain(product.MinAmount) + " to " + Plain(product.MaxAmount) + ".";
    }

    private static EstimatedOffer Offer(LoanProduct product, decimal? requested, EligibilityLevel eligibility)
    {
        var amount = requested is null
            ? product.MinAmount
            : Math.Min(Math.Max(requested.Value, product.MinAmount), product.MaxAmount);
        var rate = eligibility switch
        {
            EligibilityLevel.LIKELY_ELIGIBLE => product.InterestRateFrom,
            EligibilityLevel.MAYBE_ELIGIBLE => Math.Round((product.InterestRateFrom + product.InterestRateTo) / 2, 2,
                MidpointRounding.AwayFromZero),
            _ => product.InterestRateTo
        };
        return new EstimatedOffer(LoanNumbers.Scale2(amount), LoanNumbers.Scale2(rate), OfferTenureMonths,
            Emi(amount, rate, OfferTenureMonths));
    }

    /// <summary>Reducing balance EMI: P * r * (1 + r)^n / ((1 + r)^n - 1) with r the monthly rate.</summary>
    public static decimal Emi(decimal principal, decimal annualRatePercent, int months)
    {
        if (annualRatePercent == 0)
        {
            return LoanNumbers.Scale2(principal / months);
        }

        var monthlyRate = annualRatePercent / 1200m;
        var growth = 1m;
        for (int i = 0; i < months; i++)
        {
            growth *= 1 + monthlyRate;
        }

        return LoanNumbers.Scale2(principal * monthlyRate * growth / (growth - 1));
    }

    private static string Plain(decimal value) => LoanNumbers.Plain(value);

    private static string Label(LoanCategory category) => category.ToString().ToLowerInvariant();
}
