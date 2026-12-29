using BankPilot.Loan.Entity;
using BankPilot.Loan.Exceptions;
using BankPilot.Loan.Repository;
using BankPilot.Loan.Service;
using BankPilot.Notification.Dto;

namespace BankPilot.Notification.Service;

public class ApplicationStatusServiceImpl(ILoanApplicationRepository applicationRepository,
    ILoanDocumentRepository documentRepository, IDocumentValidator documentValidator) : IApplicationStatusService
{
    public const string UploadPendingStep = "Upload the pending document so the officer can proceed.";

    public ApplicationStatusResponse GetStatus(Guid applicationId)
    {
        var application = applicationRepository.FindById(applicationId) ?? throw new ApplicationNotFoundException();
        var documents = documentRepository.FindByApplicationIdOrderByUploadedAtAsc(applicationId);
        var validations = new List<DocumentValidationResponse>();
        var uploaded = new HashSet<DocumentType>();
        var pendingItems = new List<string>();
        var updatedAt = application.UpdatedAt ?? application.CreatedAt;
        var reuploads = new List<string>();

        foreach (var document in documents)
        {
            // Validation is computed on read; the stored value stays PENDING.
            var result = documentValidator.Validate(document.DocumentType, document.FileName, document.SizeBytes);
            validations.Add(new DocumentValidationResponse(document.DocumentId, document.DocumentType,
                result.Status, result.Issues.ToList()));
            uploaded.Add(document.DocumentType);
            if (result.Status == ValidationStatus.INVALID)
            {
                reuploads.Add("Re-upload " + document.DocumentType);
            }

            if (document.UploadedAt > updatedAt)
            {
                updatedAt = document.UploadedAt;
            }
        }

        foreach (var required in application.RequiredDocuments)
        {
            if (!uploaded.Contains(required))
            {
                pendingItems.Add("Upload " + required);
            }
        }

        pendingItems.AddRange(reuploads);
        return new ApplicationStatusResponse(application.ApplicationId, application.Status, application.Priority,
            validations, pendingItems, NextStep(application.Status, pendingItems),
            DateTime.SpecifyKind(updatedAt, DateTimeKind.Utc));
    }

    public static string NextStep(ApplicationStatus status, List<string> pendingItems) => status switch
    {
        ApplicationStatus.DRAFT => pendingItems.Count == 0 ? "Submit your application for review." : UploadPendingStep,
        ApplicationStatus.SUBMITTED => "Your application is submitted and waiting for an officer to pick it up.",
        ApplicationStatus.UNDER_REVIEW => pendingItems.Count == 0 ? "An officer is reviewing your application."
            : UploadPendingStep,
        ApplicationStatus.APPROVED => "Your loan is approved and will be disbursed shortly.",
        ApplicationStatus.REJECTED => "Your application was not approved. Contact your branch for details.",
        ApplicationStatus.DISBURSED => "Your loan has been disbursed. No further action is needed.",
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };
}
