using System.Text;
using BankPilot.Common;
using BankPilot.Loan.Dto;
using BankPilot.Loan.Entity;
using BankPilot.Loan.Event;
using BankPilot.Loan.Exceptions;
using BankPilot.Loan.Repository;
using BankPilot.Loan.Service;
using BankPilot.Profile.Dto;
using BankPilot.Profile.Exceptions;
using BankPilot.Profile.Service;
using Microsoft.AspNetCore.Http;
using NSubstitute;

namespace BankPilot.Tests.Loan;

public class LoanApplicationServiceImplTest
{
    private readonly ILoanApplicationRepository _applications = Substitute.For<ILoanApplicationRepository>();
    private readonly ILoanProductRepository _products = Substitute.For<ILoanProductRepository>();
    private readonly ILoanDocumentRepository _documents = Substitute.For<ILoanDocumentRepository>();
    private readonly IProfileService _profiles = Substitute.For<IProfileService>();
    private readonly ILoanAccountNumberGenerator _generator = Substitute.For<ILoanAccountNumberGenerator>();
    private readonly IEventPublisher _events = Substitute.For<IEventPublisher>();
    private readonly LoanApplicationServiceImpl _service;

    public LoanApplicationServiceImplTest()
    {
        _applications.Save(Arg.Any<LoanApplication>()).Returns(c => c.Arg<LoanApplication>());
        _service = new LoanApplicationServiceImpl(_applications, _products, _documents, _profiles, _generator,
            _events, new PassthroughLoanTransaction());
    }

    private static CreateLoanApplicationRequest Request(decimal amount = 100000m) =>
        new(LoanTestData.ProfileId, "PL-001", amount, 24, "Renovation");

    [Fact]
    public void CreateApplicationStoresDraftWithProductDocuments()
    {
        _products.FindById("PL-001").Returns(LoanTestData.PersonalLoan());

        var response = _service.CreateApplication(Request());

        Assert.Equal(ApplicationStatus.DRAFT, response.Status);
        Assert.Equal(100000.00m, response.RequestedAmount);
        Assert.Equal(LoanTestData.PersonalDocuments, response.RequiredDocuments);
        Assert.Null(response.LoanAccountNumber);
    }

    [Fact]
    public void CreateApplicationRejectsAmountOutsideProductRange()
    {
        _products.FindById("PL-001").Returns(LoanTestData.PersonalLoan());

        var ex = Assert.Throws<InvalidLoanRequestException>(() => _service.CreateApplication(Request(1000m)));

        Assert.Equal("requestedAmount must be between 50000 and 2000000", ex.Message);
        _applications.DidNotReceive().Save(Arg.Any<LoanApplication>());
    }

    [Fact]
    public void CreateApplicationFailsForUnknownProduct()
    {
        Assert.Throws<LoanProductNotFoundException>(() => _service.CreateApplication(Request()));
    }

    [Fact]
    public void CreateApplicationPropagatesMissingProfile()
    {
        _profiles.GetProfile(LoanTestData.ProfileId).Returns(_ => throw new ProfileNotFoundException());

        Assert.Throws<ProfileNotFoundException>(() => _service.CreateApplication(Request()));
    }

    [Fact]
    public void SubmitListsMissingDocumentsInEnumOrder()
    {
        _applications.FindById(LoanTestData.ApplicationId).Returns(LoanTestData.Application(ApplicationStatus.DRAFT));
        _documents.FindDistinctDocumentTypesByApplicationId(LoanTestData.ApplicationId)
            .Returns([DocumentType.ADDRESS_PROOF]);

        var ex = Assert.Throws<DocumentsMissingException>(() => _service.Submit(LoanTestData.ApplicationId));

        Assert.Equal("Missing documents - ID_PROOF, SALARY_SLIP, BANK_STATEMENT", ex.Message);
    }

    [Fact]
    public void SubmitMovesToSubmittedAndPublishesEvent()
    {
        _applications.FindById(LoanTestData.ApplicationId).Returns(LoanTestData.Application(ApplicationStatus.DRAFT));
        _documents.FindDistinctDocumentTypesByApplicationId(LoanTestData.ApplicationId)
            .Returns(LoanTestData.PersonalDocuments);

        var response = _service.Submit(LoanTestData.ApplicationId);

        Assert.Equal(ApplicationStatus.SUBMITTED, response.Status);
        _events.Received(1).Publish(new ApplicationStatusChangedEvent(LoanTestData.ApplicationId,
            LoanTestData.ProfileId, ApplicationStatus.SUBMITTED));
    }

    [Fact]
    public void SubmitRejectsNonDraftAndUnknown()
    {
        _applications.FindById(LoanTestData.ApplicationId).Returns(LoanTestData.Application(ApplicationStatus.SUBMITTED));

        Assert.Throws<ApplicationNotDraftException>(() => _service.Submit(LoanTestData.ApplicationId));
        Assert.Throws<ApplicationNotFoundException>(() => _service.Submit(Guid.NewGuid()));
    }

    [Theory]
    [InlineData(ApplicationStatus.SUBMITTED, ApplicationStatus.UNDER_REVIEW)]
    [InlineData(ApplicationStatus.UNDER_REVIEW, ApplicationStatus.APPROVED)]
    public void AdvanceStatusMovesOneStep(ApplicationStatus from, ApplicationStatus to)
    {
        _applications.FindById(LoanTestData.ApplicationId).Returns(LoanTestData.Application(from));

        Assert.Equal(to, _service.AdvanceStatus(LoanTestData.ApplicationId).Status);
    }

    [Fact]
    public void AdvanceToDisbursedAssignsUniqueNumberAndLinksProfile()
    {
        _applications.FindById(LoanTestData.ApplicationId).Returns(LoanTestData.Application(ApplicationStatus.APPROVED));
        _generator.Generate().Returns("LN-2026-000001", "LN-2026-000002");
        _applications.ExistsByLoanAccountNumber("LN-2026-000001").Returns(true);

        var response = _service.AdvanceStatus(LoanTestData.ApplicationId);

        Assert.Equal(ApplicationStatus.DISBURSED, response.Status);
        Assert.Equal("LN-2026-000002", response.LoanAccountNumber);
        _profiles.Received(1).LinkDisbursedLoan(LoanTestData.ProfileId, LoanTestData.ApplicationId, "LN-2026-000002");
    }

    [Fact]
    public void AdvanceToDisbursedFailsWhenNoUniqueNumberFound()
    {
        _applications.FindById(LoanTestData.ApplicationId).Returns(LoanTestData.Application(ApplicationStatus.APPROVED));
        _generator.Generate().Returns("LN-2026-000001");
        _applications.ExistsByLoanAccountNumber(Arg.Any<string>()).Returns(true);

        Assert.Throws<InvalidOperationException>(() => _service.AdvanceStatus(LoanTestData.ApplicationId));
        _generator.Received(LoanApplicationServiceImpl.MaxAccountNumberAttempts).Generate();
    }

    [Theory]
    [InlineData(ApplicationStatus.DRAFT)]
    [InlineData(ApplicationStatus.REJECTED)]
    [InlineData(ApplicationStatus.DISBURSED)]
    public void AdvanceStatusRejectsTerminalOrDraft(ApplicationStatus from)
    {
        _applications.FindById(LoanTestData.ApplicationId).Returns(LoanTestData.Application(from));

        var ex = Assert.Throws<InvalidStatusTransitionException>(() => _service.AdvanceStatus(LoanTestData.ApplicationId));

        Assert.Equal("Cannot advance application from " + from, ex.Message);
    }

    [Fact]
    public void RejectOnlyFromUnderReview()
    {
        _applications.FindById(LoanTestData.ApplicationId).Returns(LoanTestData.Application(ApplicationStatus.UNDER_REVIEW));
        Assert.Equal(ApplicationStatus.REJECTED, _service.Reject(LoanTestData.ApplicationId).Status);

        _applications.FindById(LoanTestData.ApplicationId).Returns(LoanTestData.Application(ApplicationStatus.APPROVED));
        var ex = Assert.Throws<InvalidStatusTransitionException>(() => _service.Reject(LoanTestData.ApplicationId));
        Assert.Equal("Cannot move application from APPROVED to REJECTED", ex.Message);
    }
}

public class LoanDocumentServiceImplTest
{
    private readonly ILoanDocumentRepository _documents = Substitute.For<ILoanDocumentRepository>();
    private readonly ILoanApplicationRepository _applications = Substitute.For<ILoanApplicationRepository>();
    private readonly IDocumentValidator _validator = Substitute.For<IDocumentValidator>();
    private readonly IEventPublisher _events = Substitute.For<IEventPublisher>();
    private readonly LoanDocumentServiceImpl _service;

    public LoanDocumentServiceImplTest()
    {
        _documents.Save(Arg.Any<LoanDocument>()).Returns(c =>
        {
            var d = c.Arg<LoanDocument>();
            d.DocumentId = LoanTestData.DocumentId;
            return d;
        });
        _service = new LoanDocumentServiceImpl(_documents, _applications, _validator, _events,
            new PassthroughLoanTransaction());
    }

    private static IFormFile File(string name, string content)
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", name)
        {
            Headers = new HeaderDictionary(),
            ContentType = "application/pdf"
        };
    }

    [Fact]
    public void UploadStoresPendingMetadataAndPublishesEvent()
    {
        _applications.ExistsById(LoanTestData.ApplicationId).Returns(true);

        var response = _service.Upload(LoanTestData.ApplicationId, DocumentType.ID_PROOF, File("id.pdf", "abc"));

        Assert.Equal(ValidationStatus.PENDING, response.ValidationStatus);
        Assert.Equal("id.pdf", response.FileName);
        _events.Received(1).Publish(new DocumentUploadedEvent(LoanTestData.ApplicationId));
    }

    [Fact]
    public void UploadRejectsEmptyFileAndUnknownApplication()
    {
        var empty = Assert.Throws<InvalidLoanRequestException>(() =>
            _service.Upload(LoanTestData.ApplicationId, DocumentType.ID_PROOF, File("a.pdf", "")));
        Assert.Equal("file is mandatory", empty.Message);

        Assert.Throws<ApplicationNotFoundException>(() =>
            _service.Upload(LoanTestData.ApplicationId, DocumentType.ID_PROOF, File("a.pdf", "x")));
        _documents.DidNotReceive().Save(Arg.Any<LoanDocument>());
    }

    [Theory]
    [InlineData(null, "document")]
    [InlineData("C:\\temp\\x.pdf", "x.pdf")]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData("a\u0000b\nc.pdf", "abc.pdf")]
    [InlineData("   ", "document")]
    public void SanitizeFileNameKeepsSafeBaseName(string? input, string expected)
    {
        Assert.Equal(expected, LoanDocumentServiceImpl.SanitizeFileName(input));
    }

    [Fact]
    public void SanitizeFileNameCapsLength()
    {
        Assert.Equal(255, LoanDocumentServiceImpl.SanitizeFileName(new string('a', 400) + ".pdf").Length);
    }
}

public class LoanNeedAnalysisServiceImplTest
{
    private readonly ILoanProductRepository _products = Substitute.For<ILoanProductRepository>();
    private readonly LoanNeedAnalysisServiceImpl _service;

    public LoanNeedAnalysisServiceImplTest()
    {
        _products.FindByCategoryOrderByProductIdAsc(LoanCategory.PERSONAL).Returns([LoanTestData.PersonalLoan()]);
        _products.FindByCategoryOrderByProductIdAsc(LoanCategory.EDUCATION).Returns([]);
        _products.FindByCategoryOrderByProductIdAsc(LoanCategory.VEHICLE)
            .Returns([LoanTestData.Product("VL-001", LoanCategory.VEHICLE)]);
        _service = new LoanNeedAnalysisServiceImpl(_products);
    }

    private static AnalyzeNeedRequest Req(string text, decimal? income, decimal? amount) =>
        new(LoanTestData.ProfileId, text, income, amount);

    [Fact]
    public void VehicleKeywordPicksVehicleCategory()
    {
        var r = _service.Analyze(Req("I want to buy a car", 100000m, 500000m));
        Assert.Equal(LoanCategory.VEHICLE, r.SuggestedCategory);
        Assert.Equal(EligibilityLevel.LIKELY_ELIGIBLE, r.Eligibility);
    }

    [Fact]
    public void HomeRenovationIsPersonal()
    {
        Assert.Equal(LoanCategory.PERSONAL, _service.Analyze(Req("home renovation", null, null)).SuggestedCategory);
    }

    [Fact]
    public void MissingCategoryProductFallsBackToPersonal()
    {
        var r = _service.Analyze(Req("pay my tuition", 100000m, 100000m));
        Assert.Equal(LoanCategory.PERSONAL, r.SuggestedCategory);
        Assert.Contains("No education product is available, so a personal loan is suggested instead.", r.Reasons);
    }

    [Theory]
    [InlineData(10000, 100000, EligibilityLevel.NOT_ELIGIBLE)]
    [InlineData(30000, 100000, EligibilityLevel.MAYBE_ELIGIBLE)]
    [InlineData(100000, 3000000, EligibilityLevel.NOT_ELIGIBLE)]
    [InlineData(100000, 10000, EligibilityLevel.MAYBE_ELIGIBLE)]
    public void EligibilityRules(int income, int amount, EligibilityLevel expected)
    {
        Assert.Equal(expected, _service.Analyze(Req("personal", income, amount)).Eligibility);
    }

    [Fact]
    public void MissingInputsAreMaybeAndOfferStartsAtMinimum()
    {
        var r = _service.Analyze(Req("personal", null, null));
        Assert.Equal(EligibilityLevel.MAYBE_ELIGIBLE, r.Eligibility);
        Assert.Equal(50000.00m, r.EstimatedOffer.Amount);
        Assert.Equal(12.50m, r.EstimatedOffer.InterestRate);
        Assert.Equal(36, r.EstimatedOffer.TenureMonths);
    }

    [Fact]
    public void EmiMatchesReducingBalanceFormula()
    {
        Assert.Equal(3250.24m, LoanNeedAnalysisServiceImpl.Emi(100000m, 10.5m, 36));
        Assert.Equal(2777.78m, LoanNeedAnalysisServiceImpl.Emi(100000m, 0m, 36));
    }

    [Fact]
    public void SameInputGivesIdenticalOutput()
    {
        var a = System.Text.Json.JsonSerializer.Serialize(_service.Analyze(Req("car", 90000m, 400000m)));
        var b = System.Text.Json.JsonSerializer.Serialize(_service.Analyze(Req("car", 90000m, 400000m)));
        Assert.Equal(a, b);
    }
}

public class LoanSupportingServicesTest
{
    [Fact]
    public void ProductServiceFiltersByCategory()
    {
        var repo = Substitute.For<ILoanProductRepository>();
        repo.FindByCategoryOrderByProductIdAsc(LoanCategory.PERSONAL).Returns([LoanTestData.PersonalLoan()]);
        repo.FindAllByOrderByProductIdAsc().Returns([LoanTestData.PersonalLoan(), LoanTestData.Product("HL-001", LoanCategory.HOME)]);
        var service = new LoanProductServiceImpl(repo);

        Assert.Single(service.ListProducts(LoanCategory.PERSONAL));
        Assert.Equal(2, service.ListProducts(null).Count);
    }

    [Fact]
    public void MockValidatorRules()
    {
        var v = new MockDocumentValidator();
        Assert.Equal(ValidationStatus.INVALID, v.Validate(DocumentType.ID_PROOF, "a.pdf", 0).Status);
        Assert.Equal(ValidationStatus.NEEDS_REVIEW, v.Validate(DocumentType.SALARY_SLIP, "Mismatch.pdf", 5).Status);
        Assert.Equal(ValidationStatus.VALID, v.Validate(DocumentType.ID_PROOF, "mismatch.pdf", 5).Status);
    }

    [Fact]
    public void GeneratorFormatsYearAndPaddedSuffix()
    {
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero));
        var generator = new RandomLoanAccountNumberGenerator(clock, bound => 42);

        Assert.Equal("LN-2026-000042", generator.Generate());
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    [Fact]
    public void SeederSkipsWhenProductsExistAndSeedsFiveOtherwise()
    {
        var repo = Substitute.For<ILoanProductRepository>();
        repo.Count().Returns(1);
        new LoanProductSeeder(repo).Seed();
        repo.DidNotReceive().SaveAll(Arg.Any<IEnumerable<LoanProduct>>());

        repo.Count().Returns(0);
        new LoanProductSeeder(repo).Seed();
        repo.Received(1).SaveAll(Arg.Is<IEnumerable<LoanProduct>>(p => p.Count() == 5));
    }
}
