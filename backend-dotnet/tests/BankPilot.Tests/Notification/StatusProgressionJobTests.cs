using BankPilot.Loan.Entity;
using BankPilot.Loan.Exceptions;
using BankPilot.Loan.Repository;
using BankPilot.Loan.Service;
using BankPilot.Notification.Service;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace BankPilot.Tests.Notification;

public class StatusProgressionJobTests
{
    private readonly ILoanApplicationRepository _applicationRepository = Substitute.For<ILoanApplicationRepository>();
    private readonly ILoanApplicationService _applicationService = Substitute.For<ILoanApplicationService>();

    private StatusProgressionJob Job()
    {
        var services = new ServiceCollection();
        services.AddSingleton(_applicationRepository);
        services.AddSingleton(_applicationService);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["BankPilot:StatusProgression:StepDelaySeconds"] = "5"
        }).Build();
        return new StatusProgressionJob(services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            configuration, TimeProvider.System, NullLogger<StatusProgressionJob>.Instance);
    }

    private static LoanApplication Application(DateTime? updatedAt, DateTime createdAt) =>
        new()
        {
            ApplicationId = Guid.NewGuid(),
            Status = ApplicationStatus.SUBMITTED,
            UpdatedAt = updatedAt,
            CreatedAt = createdAt
        };

    [Fact]
    public void DueApplicationsAreAdvancedAndNotDueOnesAreSkipped()
    {
        var due = Application(DateTime.UtcNow.AddSeconds(-30), DateTime.UtcNow.AddSeconds(-60));
        var dueByCreation = Application(null, DateTime.UtcNow.AddSeconds(-30));
        var notDue = Application(DateTime.UtcNow, DateTime.UtcNow.AddSeconds(-60));
        _applicationRepository.FindByStatusIn(Arg.Any<IEnumerable<ApplicationStatus>>())
            .Returns([due, dueByCreation, notDue]);

        Job().AdvanceDueApplications();

        _applicationService.Received().AdvanceStatus(due.ApplicationId);
        _applicationService.Received().AdvanceStatus(dueByCreation.ApplicationId);
        _applicationService.DidNotReceive().AdvanceStatus(notDue.ApplicationId);
    }

    [Fact]
    public void OneFailureDoesNotStopTheOtherApplications()
    {
        var failing = Application(DateTime.UtcNow.AddSeconds(-30), DateTime.UtcNow.AddSeconds(-60));
        var healthy = Application(DateTime.UtcNow.AddSeconds(-30), DateTime.UtcNow.AddSeconds(-60));
        _applicationRepository.FindByStatusIn(Arg.Any<IEnumerable<ApplicationStatus>>()).Returns([failing, healthy]);
        _applicationService.When(s => s.AdvanceStatus(failing.ApplicationId))
            .Do(_ => throw new InvalidStatusTransitionException("DISBURSED"));

        Job().AdvanceDueApplications();

        _applicationService.Received().AdvanceStatus(healthy.ApplicationId);
    }
}
