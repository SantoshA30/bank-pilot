using BankPilot.Notification.Dto;
using BankPilot.Notification.Entity;

namespace BankPilot.Notification.Service;

public interface INotificationService
{
    /// <summary>Lists the notifications of a profile, newest first; null filters mean no filter.</summary>
    List<NotificationResponse> List(Guid profileId, bool unreadOnly, NotificationType? type);

    /// <summary>Marks a notification as read; repeating the call is harmless.</summary>
    NotificationResponse MarkRead(Guid notificationId);

    /// <summary>Creates a notification (internal use by listeners and other services; not exposed over HTTP).</summary>
    NotificationResponse Create(Guid profileId, NotificationType type, string title, string message,
        Guid? applicationId, string? referenceKey);
}

public interface IApplicationStatusService
{
    /// <summary>Status, document validation results, pending items and next step of an application.</summary>
    ApplicationStatusResponse GetStatus(Guid applicationId);
}

public interface IApplicationPriorityService
{
    /// <summary>Flags or unflags an application as urgent; urgent applications get an alert and suggestions.</summary>
    PriorityResultResponse SetPriority(Guid applicationId, SetPriorityRequest request);
}

/// <summary>Strictly increasing sequence used to order notifications created within the same instant (single instance).</summary>
public interface INotificationSequence
{
    long Next();
}
