using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using BankPilot.Loan.Dto;
using BankPilot.Loan.Entity;
using BankPilot.Loan.Repository;
using Microsoft.EntityFrameworkCore;

namespace BankPilot.Tests.Loan;

public class LoanDtoTest
{
    // MVC validates records through attributes on the primary-constructor parameters, so do the same here.
    private static List<string> Errors(object o)
    {
        var errors = new List<string>();
        var ctor = o.GetType().GetConstructors().Single(c => c.GetParameters().Length > 0);
        foreach (var parameter in ctor.GetParameters())
        {
            var value = o.GetType().GetProperty(parameter.Name!)!.GetValue(o);
            var context = new ValidationContext(o) { MemberName = parameter.Name };
            foreach (var attribute in parameter.GetCustomAttributes(typeof(ValidationAttribute), false)
                         .Cast<ValidationAttribute>())
            {
                var result = attribute.GetValidationResult(value, context);
                if (result is not null)
                {
                    errors.Add(result.ErrorMessage!);
                }
            }
        }

        return errors;
    }

    private static CreateLoanApplicationRequest Create(decimal? amount = 100000m, int? tenure = 24,
        string? productId = "PL-001", Guid? profile = null) =>
        new(profile ?? LoanTestData.ProfileId, productId, amount, tenure, "p");

    [Fact]
    public void ValidCreateRequestHasNoErrors() => Assert.Empty(Errors(Create()));

    [Fact]
    public void CreateRequestMandatoryFields()
    {
        var errors = Errors(new CreateLoanApplicationRequest(null, null, null, null, null));
        Assert.Contains("profileId is mandatory", errors);
        Assert.Contains("productId is mandatory", errors);
        Assert.Contains("requestedAmount is mandatory", errors);
        Assert.Contains("tenureMonths is mandatory", errors);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    public void NonPositiveAmountRejected(string amount)
    {
        Assert.Contains("requestedAmount must be positive", Errors(Create(decimal.Parse(amount))));
    }

    [Theory]
    [InlineData("1.234")]
    [InlineData("12345678901234")]
    public void AmountDigitsLimited(string amount)
    {
        Assert.Contains("requestedAmount must have at most 13 integer digits and 2 decimals",
            Errors(Create(decimal.Parse(amount))));
    }

    [Fact]
    public void AmountAtLimitsAccepted()
    {
        Assert.Empty(Errors(Create(decimal.Parse("9999999999999.99"))));
    }

    [Fact]
    public void ZeroTenureRejected() => Assert.Contains("tenureMonths must be positive", Errors(Create(tenure: 0)));

    [Fact]
    public void LongTextsRejected()
    {
        var errors = Errors(new CreateLoanApplicationRequest(LoanTestData.ProfileId, new string('a', 256), 1000m, 1,
            new string('b', 256)));
        Assert.Contains("productId must be at most 255 characters", errors);
        Assert.Contains("purpose must be at most 255 characters", errors);
    }

    [Fact]
    public void AnalyzeRequestRules()
    {
        var errors = Errors(new AnalyzeNeedRequest(null, new string('a', 2001), -1m, 0m));
        Assert.Contains("profileId is mandatory", errors);
        Assert.Contains("description must be at most 2000 characters", errors);
        Assert.Contains("monthlyIncome must be positive", errors);
        Assert.Contains("requestedAmount must be positive", errors);
        Assert.Contains("description is mandatory", Errors(new AnalyzeNeedRequest(LoanTestData.ProfileId, null, null, null)));
    }

    [Fact]
    public void AnalyzeToStringOmitsPersonalData()
    {
        var text = new AnalyzeNeedRequest(LoanTestData.ProfileId, "secret text", 55555m, null).ToString();
        Assert.DoesNotContain("secret", text);
        Assert.DoesNotContain("55555", text);
    }

    [Theory]
    [InlineData("1e999999999")]
    [InlineData("-1e999999999")]
    public void AbsurdExponentsFailDigitsValidationInsteadOfMalformed(string raw)
    {
        var amount = LoanDecimalConverter.Parse(raw);
        Assert.Contains("requestedAmount must have at most 13 integer digits and 2 decimals", Errors(Create(amount)));
    }

    [Fact]
    public void JsonAcceptsNumbersAndNumericStrings()
    {
        var opts = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var a = JsonSerializer.Deserialize<CreateLoanApplicationRequest>(
            $$"""{"profileId":"{{LoanTestData.ProfileId}}","productId":"PL-001","requestedAmount":"49999.99","tenureMonths":12}""", opts)!;
        var b = JsonSerializer.Deserialize<CreateLoanApplicationRequest>(
            $$"""{"profileId":"{{LoanTestData.ProfileId}}","productId":"PL-001","requestedAmount":49999.99,"tenureMonths":12}""", opts)!;
        Assert.Equal(49999.99m, a.RequestedAmount);
        Assert.Equal(49999.99m, b.RequestedAmount);
    }
}

public class LoanRepositoryTest : IDisposable
{
    private readonly LoanDbFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void ApplicationRoundTripIncrementsVersionAndEnforcesUniqueAccountNumber()
    {
        var repo = new LoanApplicationRepository(_fixture.Db);
        var saved = repo.Save(LoanTestData.Application(ApplicationStatus.DISBURSED, "LN-2026-000001"));
        saved.Status = ApplicationStatus.DISBURSED;
        saved.Purpose = "changed";
        repo.Save(saved);

        using var other = _fixture.NewContext();
        var loaded = new LoanApplicationRepository(other).FindById(saved.ApplicationId)!;
        Assert.Equal(1, loaded.Version);
        Assert.Equal(LoanTestData.PersonalDocuments, loaded.RequiredDocuments);
        Assert.Equal(LoanTestData.CreatedAt, loaded.CreatedAt);
        Assert.True(repo.ExistsByLoanAccountNumber("LN-2026-000001"));
        Assert.Equal(1, repo.Count());

        var duplicate = LoanTestData.Application(ApplicationStatus.DISBURSED, "LN-2026-000001");
        duplicate.ApplicationId = Guid.NewGuid();
        Assert.Throws<DbUpdateException>(() => repo.Save(duplicate));
    }

    [Fact]
    public void StaleUpdateThrowsConcurrencyException()
    {
        var repo = new LoanApplicationRepository(_fixture.Db);
        var saved = repo.Save(LoanTestData.Application(ApplicationStatus.DRAFT));

        using var other = _fixture.NewContext();
        var copy = new LoanApplicationRepository(other).FindById(saved.ApplicationId)!;
        copy.Purpose = "first";
        new LoanApplicationRepository(other).Save(copy);

        saved.Purpose = "second";
        Assert.Throws<DbUpdateConcurrencyException>(() => repo.Save(saved));
    }

    [Fact]
    public void DocumentQueries()
    {
        var repo = new LoanDocumentRepository(_fixture.Db);
        var t = LoanTestData.CreatedAt;
        repo.Save(Doc(DocumentType.ID_PROOF, t.AddMinutes(2)));
        repo.Save(Doc(DocumentType.ID_PROOF, t.AddMinutes(1)));
        repo.Save(Doc(DocumentType.ADDRESS_PROOF, t));

        var ordered = repo.FindByApplicationIdOrderByUploadedAtAsc(LoanTestData.ApplicationId);
        Assert.Equal(t, ordered[0].UploadedAt);
        Assert.Equal(3, ordered.Count);
        Assert.Equal(2, repo.FindDistinctDocumentTypesByApplicationId(LoanTestData.ApplicationId).Count);
        Assert.True(repo.ExistsByApplicationIdAndDocumentType(LoanTestData.ApplicationId, DocumentType.ADDRESS_PROOF));
        Assert.False(repo.ExistsByApplicationIdAndDocumentType(LoanTestData.ApplicationId, DocumentType.OTHER));
    }

    private static LoanDocument Doc(DocumentType type, DateTime uploadedAt) => new()
    {
        ApplicationId = LoanTestData.ApplicationId,
        DocumentType = type,
        FileName = "f.pdf",
        ContentType = "application/pdf",
        SizeBytes = 10,
        Issues = ["x"],
        UploadedAt = uploadedAt
    };

    [Fact]
    public void ProductQueriesOrderByIdAndFilterByCategory()
    {
        var repo = new LoanProductRepository(_fixture.Db);
        repo.SaveAll([LoanTestData.Product("PL-002", LoanCategory.PERSONAL), LoanTestData.PersonalLoan(),
            LoanTestData.Product("HL-001", LoanCategory.HOME)]);

        Assert.Equal(["HL-001", "PL-001", "PL-002"], repo.FindAllByOrderByProductIdAsc().Select(p => p.ProductId));
        Assert.Equal(["PL-001", "PL-002"],
            repo.FindByCategoryOrderByProductIdAsc(LoanCategory.PERSONAL).Select(p => p.ProductId));
        Assert.Equal(50000.00m, repo.FindById("PL-001")!.MinAmount);
        Assert.Equal(3, repo.Count());
    }
}
