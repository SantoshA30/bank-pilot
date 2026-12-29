using BankPilot.Loan.Entity;

namespace BankPilot.Loan.Event;

/// <summary>Published inside the transaction that changes the status of a loan application.</summary>
public record ApplicationStatusChangedEvent(Guid ApplicationId, Guid ProfileId, ApplicationStatus NewStatus);

/// <summary>Published inside the transaction that stores an uploaded document.</summary>
public record DocumentUploadedEvent(Guid ApplicationId);
