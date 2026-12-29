using BankPilot.Data;
using BankPilot.Loan.Entity;
using BankPilot.Loan.Exceptions;
using BankPilot.Loan.Repository;
using BankPilot.Notification.Dto;
using BankPilot.Notification.Entity;
using BankPilot.Notification.Exceptions;
using BankPilot.Notification.Repository;
using Microsoft.EntityFrameworkCore;

namespace BankPilot.Notification.Service;

public class ApplicationPriorityServiceImpl(ILoanApplicationRepository applicationRepository,
    IPriorityDetailRepository detailRepository, INotificationService notificationService, BankPilotDbContext db,
    TimeProvider timeProvider) : IApplicationPriorityService
{
    public static readonly List<string> UrgentSuggestions =
    [
        "Pre-approved top-up of 100000 on your existing loan",
        "Overdraft facility up to 50000"
    ];

    public PriorityResultResponse SetPriority(Guid applicationId, SetPriorityRequest request)
    {
        // Validate the request before looking the application up.
        if (request.Deadline is not null && request.Deadline < DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime))
        {
            throw new InvalidPriorityRequestException("deadline must be a future date");
        }

        // Several saves must commit or roll back together; reuse an ambient transaction if there is one.
        using var tx = db.Database.CurrentTransaction is null ? db.Database.BeginTransaction() : null;
        var result = Apply(applicationId, request);
        tx?.Commit();
        return result;
    }

    private PriorityResultResponse Apply(Guid applicationId, SetPriorityRequest request)
    {
        var application = applicationRepository.FindById(applicationId) ?? throw new ApplicationNotFoundException();
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var now = new DateTime(utcNow.Ticks - utcNow.Ticks % 10, DateTimeKind.Utc);
        var previous = application.Priority;
        application.Priority = request.Priority!.Value;
        application.UpdatedAt = now;
        applicationRepository.Save(application);

        if (request.Priority == ApplicationPriority.URGENT)
        {
            var detail = detailRepository.FindById(applicationId) ?? new PriorityDetail();
            detail.ApplicationId = applicationId;
            detail.Reason = request.Reason;
            detail.Deadline = request.Deadline;
            detail.UpdatedAt = now;
            detailRepository.Save(detail);

            if (previous != ApplicationPriority.URGENT)
            {
                notificationService.Create(application.ProfileId, NotificationType.URGENT_ALERT,
                    "Urgent application flagged",
                    "Your application has been flagged as urgent and will be processed with priority.",
                    applicationId, null);
            }

            return new PriorityResultResponse(applicationId, ApplicationPriority.URGENT, request.Deadline,
                UrgentSuggestions);
        }

        detailRepository.DeleteById(applicationId);
        return new PriorityResultResponse(applicationId, ApplicationPriority.NORMAL, null, []);
    }
}
