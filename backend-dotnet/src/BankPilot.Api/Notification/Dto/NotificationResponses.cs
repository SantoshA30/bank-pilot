using BankPilot.Loan.Entity;
using BankPilot.Notification.Entity;

namespace BankPilot.Notification.Dto;

public record ApplicationStatusResponse(Guid ApplicationId, ApplicationStatus Status, ApplicationPriority Priority,
    List<DocumentValidationResponse> Documents, List<string> PendingItems, string NextStep, DateTime UpdatedAt);

public record DocumentValidationResponse(Guid DocumentId, DocumentType DocumentType,
    ValidationStatus ValidationStatus, List<string> Issues);

public record NotificationResponse(Guid NotificationId, Guid ProfileId, NotificationType Type,
    string Title, string Message, Guid? ApplicationId, bool Read, DateTime CreatedAt);

public record PriorityResultResponse(Guid ApplicationId, ApplicationPriority Priority, DateOnly? Deadline,
    List<string> AlternativeSuggestions);
