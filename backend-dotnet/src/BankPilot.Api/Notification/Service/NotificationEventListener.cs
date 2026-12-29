using System.Globalization;
using BankPilot.Common;
using BankPilot.Loan.Entity;
using BankPilot.Loan.Event;
using BankPilot.Loan.Repository;
using BankPilot.Notification.Entity;
using BankPilot.Notification.Repository;

namespace BankPilot.Notification.Service;

/// <summary>
/// Turns loan events into notifications. Handlers run synchronously inside the publisher's call, so they share
/// its scoped DbContext (and transaction) with the status change.
/// </summary>
public class NotificationEventListener(INotificationService notificationService,
    INotificationRepository notificationRepository, ILoanApplicationRepository applicationRepository,
    ILoanDocumentRepository documentRepository)
    : IEventHandler<ApplicationStatusChangedEvent>, IEventHandler<DocumentUploadedEvent>
{
    public const string StatusTitle = "Application status updated";
    public const string DocumentTitle = "Document required";

    public void Handle(ApplicationStatusChangedEvent @event) => OnStatusChanged(@event);

    public void Handle(DocumentUploadedEvent @event) => OnDocumentUploaded(@event);

    public void OnStatusChanged(ApplicationStatusChangedEvent @event)
    {
        notificationService.Create(@event.ProfileId, NotificationType.STATUS_UPDATE, StatusTitle,
            "Your application status is now " + @event.NewStatus + ".", @event.ApplicationId, null);
    }

    public void OnDocumentUploaded(DocumentUploadedEvent @event)
    {
        var application = applicationRepository.FindById(@event.ApplicationId);
        if (application is null)
        {
            return;
        }

        var uploaded = documentRepository.FindDistinctDocumentTypesByApplicationId(@event.ApplicationId).ToHashSet();
        foreach (var required in application.RequiredDocuments)
        {
            if (uploaded.Contains(required))
            {
                continue;
            }

            string key = "DOC:" + required;
            if (notificationRepository.ExistsByApplicationIdAndTypeAndReferenceKeyAndReadFalse(
                    @event.ApplicationId, NotificationType.DOCUMENT_REQUEST, key))
            {
                continue;
            }

            notificationService.Create(application.ProfileId, NotificationType.DOCUMENT_REQUEST, DocumentTitle,
                "Please upload your " + Humanize(required) + " to continue your loan application.",
                @event.ApplicationId, key);
        }
    }

    private static string Humanize(DocumentType type) =>
        type.ToString().ToLower(CultureInfo.InvariantCulture).Replace('_', ' ');
}
