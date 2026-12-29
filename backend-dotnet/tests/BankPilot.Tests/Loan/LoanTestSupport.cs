using BankPilot.Data;
using BankPilot.Loan.Entity;
using BankPilot.Loan.Repository;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BankPilot.Tests.Loan;

public static class LoanTestData
{
    public static readonly Guid ProfileId = Guid.Parse("3fa85f64-5717-4562-b3fc-2c963f66afa6");
    public static readonly Guid ApplicationId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    public static readonly Guid DocumentId = Guid.Parse("1b4e28ba-2fa1-11d2-883f-0016d3cca427");
    public static readonly DateTime CreatedAt = new(2026, 12, 7, 10, 20, 0, DateTimeKind.Utc);

    public static readonly List<DocumentType> PersonalDocuments =
        [DocumentType.ID_PROOF, DocumentType.ADDRESS_PROOF, DocumentType.SALARY_SLIP, DocumentType.BANK_STATEMENT];

    public static LoanProduct Product(string id, LoanCategory category, string minIncome = "25000",
        params DocumentType[] documents) => new()
    {
        ProductId = id,
        Name = "Product " + id,
        Category = category,
        MinAmount = 50000.00m,
        MaxAmount = 2000000.00m,
        InterestRateFrom = 10.50m,
        InterestRateTo = 14.50m,
        ProcessingFeePercent = 1.50m,
        PrepaymentTerms = "No charges after 6 months",
        CollateralRequired = false,
        MinMonthlyIncome = decimal.Parse(minIncome),
        RequiredDocuments = documents.Length == 0 ? [.. PersonalDocuments] : [.. documents]
    };

    public static LoanProduct PersonalLoan() => Product("PL-001", LoanCategory.PERSONAL);

    public static LoanApplication Application(ApplicationStatus status, string? accountNumber = null) => new()
    {
        ApplicationId = ApplicationId,
        ProfileId = ProfileId,
        ProductId = "PL-001",
        RequestedAmount = 100000.00m,
        TenureMonths = 24,
        Purpose = "Renovation",
        Status = status,
        LoanAccountNumber = accountNumber,
        RequiredDocuments = [.. PersonalDocuments],
        CreatedAt = CreatedAt
    };
}

/// <summary>Runs the action directly, like a single ambient transaction in unit tests.</summary>
public sealed class PassthroughLoanTransaction : ILoanTransaction
{
    public T Execute<T>(Func<T> action) => action();
}

public sealed class LoanDbFixture : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public LoanDbFixture()
    {
        _connection.Open();
        Db = NewContext();
        Db.Database.EnsureCreated();
    }

    public BankPilotDbContext Db { get; }

    public BankPilotDbContext NewContext() =>
        new(new DbContextOptionsBuilder<BankPilotDbContext>().UseSqlite(_connection).Options);

    public void Dispose()
    {
        Db.Dispose();
        _connection.Dispose();
    }
}
