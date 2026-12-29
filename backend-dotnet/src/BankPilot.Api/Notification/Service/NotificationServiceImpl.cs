using BankPilot.Notification.Dto;
using BankPilot.Notification.Entity;
using BankPilot.Notification.Exceptions;
using BankPilot.Notification.Repository;
using BankPilot.Profile.Service;

namespace BankPilot.Notification.Service;

public class NotificationServiceImpl(INotificationRepository repository, IProfileService profileService,
    INotificationSequence sequence, TimeProvider timeProvider) : INotificationService
{
    public List<NotificationResponse> List(Guid profileId, bool unreadOnly, NotificationType? type)
    {
        // Throws ProfileNotFoundException (404) for an unknown profile.
        profileService.GetProfile(profileId);
        return repository.FindByProfileId(profileId)
            .Where(n => !unreadOnly || !n.Read)
            .Where(n => type is null || n.Type == type)
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Seq)
            .Select(ToResponse)
            .ToList();
    }

    public NotificationResponse MarkRead(Guid notificationId)
    {
        var notification = repository.FindById(notificationId) ?? throw new NotificationNotFoundException();
        if (!notification.Read)
        {
            notification.Read = true;
            repository.Save(notification);
        }

        return ToResponse(notification);
    }

    public NotificationResponse Create(Guid profileId, NotificationType type, string title, string message,
        Guid? applicationId, string? referenceKey)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var notification = new Entity.Notification
        {
            ProfileId = profileId,
            Type = type,
            Title = title,
            Message = message,
            ApplicationId = applicationId,
            ReferenceKey = referenceKey,
            Read = false,
            CreatedAt = new DateTime(now.Ticks - now.Ticks % 10, DateTimeKind.Utc),
            Seq = sequence.Next()
        };
        return ToResponse(repository.Save(notification));
    }

    private static NotificationResponse ToResponse(Entity.Notification n) =>
        new(n.NotificationId, n.ProfileId, n.Type, n.Title, n.Message, n.ApplicationId, n.Read,
            DateTime.SpecifyKind(n.CreatedAt, DateTimeKind.Utc));
}
