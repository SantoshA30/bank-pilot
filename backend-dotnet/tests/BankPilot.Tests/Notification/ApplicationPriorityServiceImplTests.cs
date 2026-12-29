using BankPilot.Data;
using BankPilot.Loan.Entity;
using BankPilot.Loan.Exceptions;
using BankPilot.Loan.Repository;
using BankPilot.Notification.Dto;
using BankPilot.Notification.Entity;
using BankPilot.Notification.Exceptions;
using BankPilot.Notification.Repository;
using BankPilot.Notification.Service;
using NSubstitute;

namespace BankPilot.Tests.Notification;

public class ApplicationPriorityServiceImplTests : IDisposable
{
    private static readonly Guid ApplicationId = Guid.NewGuid();
    private static readonly Guid ProfileId = Guid.NewGuid();

    private readonly ILoanApplicationRepository _applicationRepository = Substitute.For<ILoanApplicationRepository>();
    private readonly IPriorityDetailRepository _detailRepository = Substitute.For<IPriorityDetailRepository>();
    private readonly INotificationService _notificationService = Substitute.For<INotificationService>();
    private readonly BankPilotDbContext _db = TestDb.Create();
    private readonly ApplicationPriorityServiceImpl _service;

    public ApplicationPriorityServiceImplTests()
    {
        _service = new ApplicationPriorityServiceImpl(_applicationRepository, _detailRepository,
            _notificationService, _db, TimeProvider.System);
    }

    public void Dispose() => _db.Dispose();

    private LoanApplication Application(ApplicationPriority priority)
    {
        var application = new LoanApplication
        {
            ApplicationId = ApplicationId,
            ProfileId = ProfileId,
            Priority = priority
        };
        _applicationRepository.FindById(ApplicationId).Returns(application);
        return application;
    }

    [Fact]
    public void UrgentFlagsTheApplicationAlertsOnceAndOffersSuggestions()
    {
        var application = Application(ApplicationPriority.NORMAL);
        _detailRepository.FindById(ApplicationId).Returns((PriorityDetail?)null);
        var today = DateOnly.FromDateTime(DateTime.Now);

        var result = _service.SetPriority(ApplicationId,
            new SetPriorityRequest(ApplicationPriority.URGENT, "Medical emergency", today));

        Assert.Equal(ApplicationPriority.URGENT, application.Priority);
        Assert.NotNull(application.UpdatedAt);
        Assert.Equal(ApplicationPriority.URGENT, result.Priority);
        Assert.Equal(today, result.Deadline);
        Assert.NotEmpty(result.AlternativeSuggestions);
        _detailRepository.Received().Save(Arg.Any<PriorityDetail>());
        _notificationService.Received().Create(ProfileId, NotificationType.URGENT_ALERT, Arg.Any<string>(),
            Arg.Any<string>(), ApplicationId, Arg.Any<string?>());
    }

    [Fact]
    public void RepeatingUrgentDoesNotCreateASecondAlert()
    {
        Application(ApplicationPriority.URGENT);
        _detailRepository.FindById(ApplicationId).Returns(new PriorityDetail());

        var result = _service.SetPriority(ApplicationId, new SetPriorityRequest(ApplicationPriority.URGENT, null, null));

        Assert.NotEmpty(result.AlternativeSuggestions);
        _notificationService.DidNotReceiveWithAnyArgs().Create(default, default, default!, default!, default, default);
    }

    [Fact]
    public void NormalResetsPriorityAndRemovesTheDetails()
    {
        var application = Application(ApplicationPriority.URGENT);

        var result = _service.SetPriority(ApplicationId, new SetPriorityRequest(ApplicationPriority.NORMAL, null, null));

        Assert.Equal(ApplicationPriority.NORMAL, application.Priority);
        Assert.Null(result.Deadline);
        Assert.Empty(result.AlternativeSuggestions);
        _detailRepository.Received().DeleteById(ApplicationId);
        _notificationService.DidNotReceiveWithAnyArgs().Create(default, default, default!, default!, default, default);
    }

    [Fact]
    public void PastDeadlineIsRejectedBeforeTheApplicationIsLookedUp()
    {
        var ex = Assert.Throws<InvalidPriorityRequestException>(() => _service.SetPriority(ApplicationId,
            new SetPriorityRequest(ApplicationPriority.URGENT, null, DateOnly.FromDateTime(DateTime.Now.AddDays(-1)))));

        Assert.Equal("deadline must be a future date", ex.Message);
        _applicationRepository.DidNotReceiveWithAnyArgs().FindById(default);
    }

    [Fact]
    public void UnknownApplicationIsNotFound()
    {
        _applicationRepository.FindById(ApplicationId).Returns((LoanApplication?)null);

        Assert.Throws<ApplicationNotFoundException>(() => _service.SetPriority(ApplicationId,
            new SetPriorityRequest(ApplicationPriority.URGENT, null, null)));

        _applicationRepository.DidNotReceiveWithAnyArgs().Save(default!);
    }
}
