using BankPilot.Loan.Entity;
using BankPilot.Loan.Exceptions;
using BankPilot.Loan.Repository;
using BankPilot.Loan.Service;
using BankPilot.Notification.Service;
using NSubstitute;

namespace BankPilot.Tests.Notification;

public class ApplicationStatusServiceImplTests
{
    private static readonly Guid ApplicationId = Guid.NewGuid();
    private static readonly DateTime Created = new(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc);

    private readonly ILoanApplicationRepository _applicationRepository = Substitute.For<ILoanApplicationRepository>();
    private readonly ILoanDocumentRepository _documentRepository = Substitute.For<ILoanDocumentRepository>();

    private ApplicationStatusServiceImpl Service() =>
        new(_applicationRepository, _documentRepository, new MockDocumentValidator());

    private void Application(ApplicationStatus status, DateTime? updatedAt) =>
        _applicationRepository.FindById(ApplicationId).Returns(new LoanApplication
        {
            ApplicationId = ApplicationId,
            Status = status,
            CreatedAt = Created,
            UpdatedAt = updatedAt,
            RequiredDocuments = [DocumentType.ID_PROOF, DocumentType.SALARY_SLIP]
        });

    private static LoanDocument Document(DocumentType type, string name, long size, DateTime uploadedAt) =>
        new()
        {
            DocumentId = Guid.NewGuid(),
            DocumentType = type,
            FileName = name,
            SizeBytes = size,
            UploadedAt = uploadedAt
        };

    [Fact]
    public void DraftWithNothingUploadedListsEveryRequiredDocumentAndFallsBackToCreatedAt()
    {
        Application(ApplicationStatus.DRAFT, null);
        _documentRepository.FindByApplicationIdOrderByUploadedAtAsc(ApplicationId).Returns([]);

        var status = Service().GetStatus(ApplicationId);

        Assert.Equal(["Upload ID_PROOF", "Upload SALARY_SLIP"], status.PendingItems);
        Assert.Equal(ApplicationStatusServiceImpl.UploadPendingStep, status.NextStep);
        Assert.Equal(Created, status.UpdatedAt);
    }

    [Fact]
    public void EmptyDocumentIsInvalidAndAsksForReuploadWhileLaterUploadMovesUpdatedAt()
    {
        Application(ApplicationStatus.DRAFT, new DateTime(2026, 12, 7, 10, 30, 0, DateTimeKind.Utc));
        var uploaded = new DateTime(2026, 12, 7, 11, 0, 0, DateTimeKind.Utc);
        _documentRepository.FindByApplicationIdOrderByUploadedAtAsc(ApplicationId).Returns(
        [
            Document(DocumentType.ID_PROOF, "id.pdf", 0, uploaded),
            Document(DocumentType.SALARY_SLIP, "salary.pdf", 10, uploaded)
        ]);

        var status = Service().GetStatus(ApplicationId);

        Assert.Equal(2, status.Documents.Count);
        Assert.Equal("INVALID", status.Documents[0].ValidationStatus.ToString());
        Assert.Equal("VALID", status.Documents[1].ValidationStatus.ToString());
        Assert.Equal(["Re-upload ID_PROOF"], status.PendingItems);
        Assert.Equal(uploaded, status.UpdatedAt);
    }

    [Fact]
    public void NextStepFollowsTheStatus()
    {
        List<string> none = [];
        Assert.Equal("Submit your application for review.", ApplicationStatusServiceImpl.NextStep(ApplicationStatus.DRAFT, none));
        foreach (var status in Enum.GetValues<ApplicationStatus>())
        {
            Assert.False(string.IsNullOrWhiteSpace(ApplicationStatusServiceImpl.NextStep(status, none)));
        }

        Assert.Equal(ApplicationStatusServiceImpl.UploadPendingStep,
            ApplicationStatusServiceImpl.NextStep(ApplicationStatus.UNDER_REVIEW, ["Upload X"]));
    }

    [Fact]
    public void UnknownApplicationIsNotFound()
    {
        _applicationRepository.FindById(ApplicationId).Returns((LoanApplication?)null);

        Assert.Throws<ApplicationNotFoundException>(() => Service().GetStatus(ApplicationId));
    }
}
