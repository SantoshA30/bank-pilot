using BankPilot.Loan.Entity;
using BankPilot.Loan.Repository;
using BankPilot.Loan.Service;

namespace BankPilot.Notification.Service;

/// <summary>
/// Demo auto-progression: moves SUBMITTED to UNDER_REVIEW to APPROVED to DISBURSED, one step per configured delay.
/// Each step goes through <see cref="ILoanApplicationService.AdvanceStatus"/>, which publishes the status event (and so
/// the STATUS_UPDATE notification) and, on disbursal, generates the loan account number and links the loan. Every
/// step runs in its own scope so one failure cannot affect the others.
/// </summary>
public class StatusProgressionJob(IServiceScopeFactory scopeFactory, IConfiguration configuration,
    TimeProvider timeProvider, ILogger<StatusProgressionJob> logger) : BackgroundService
{
    private static readonly ApplicationStatus[] Progressing =
        [ApplicationStatus.SUBMITTED, ApplicationStatus.UNDER_REVIEW, ApplicationStatus.APPROVED];

    private readonly long _stepDelaySeconds = configuration.GetValue("BankPilot:StatusProgression:StepDelaySeconds", 5L);

    private readonly int _pollIntervalMs = configuration.GetValue("BankPilot:StatusProgression:PollIntervalMs", 1000);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMilliseconds(Math.Max(1, _pollIntervalMs));
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(interval, stoppingToken);
                try
                {
                    AdvanceDueApplications();
                }
                catch (Exception ex)
                {
                    logger.LogWarning("Status progression poll failed: {Type}", ex.GetType().Name);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // shutting down
        }
    }

    public void AdvanceDueApplications()
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        List<LoanApplication> due;
        using (var scope = scopeFactory.CreateScope())
        {
            due = scope.ServiceProvider.GetRequiredService<ILoanApplicationRepository>()
                .FindByStatusIn(Progressing).ToList();
        }

        foreach (var application in due)
        {
            var lastChange = application.UpdatedAt ?? application.CreatedAt;
            if (lastChange.AddSeconds(_stepDelaySeconds) > now)
            {
                continue;
            }

            try
            {
                using var scope = scopeFactory.CreateScope();
                scope.ServiceProvider.GetRequiredService<ILoanApplicationService>().AdvanceStatus(application.ApplicationId);
            }
            catch (Exception ex)
            {
                // Never log applicant data; the id and the exception type are enough to investigate.
                logger.LogWarning("Could not advance application {ApplicationId}: {Type}", application.ApplicationId,
                    ex.GetType().Name);
            }
        }
    }
}
