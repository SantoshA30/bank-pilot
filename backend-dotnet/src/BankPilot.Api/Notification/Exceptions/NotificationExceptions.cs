using System.Net;
using BankPilot.Exceptions;

namespace BankPilot.Notification.Exceptions;

/// <summary>Base type for notification and status errors; the global exception handler maps status, code and message.</summary>
public abstract class NotificationException(HttpStatusCode status, string code, string message)
    : ApiException(status, code, message);

public class InvalidPriorityRequestException(string message)
    : NotificationException(HttpStatusCode.BadRequest, "BAD_REQUEST", message);

public class NotificationNotFoundException()
    : NotificationException(HttpStatusCode.NotFound, "NOT_FOUND", "Notification not found");
