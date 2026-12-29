using BankPilot.Notification.Dto;
using BankPilot.Notification.Entity;
using BankPilot.Notification.Service;
using Microsoft.AspNetCore.Mvc;

namespace BankPilot.Notification.Controller;

[ApiController]
public class NotificationController(INotificationService notificationService) : ControllerBase
{
    [HttpGet("/profiles/{profileId}/notifications")]
    public List<NotificationResponse> ListNotifications(Guid profileId, [FromQuery] bool unreadOnly = false,
        [FromQuery] NotificationType? type = null) =>
        notificationService.List(profileId, unreadOnly, type);

    [HttpPut("/notifications/{notificationId}/read")]
    public NotificationResponse MarkNotificationRead(Guid notificationId) =>
        notificationService.MarkRead(notificationId);
}
