using BankPilot.Common;
using BankPilot.Loan.Dto;
using BankPilot.Loan.Entity;
using BankPilot.Loan.Event;
using BankPilot.Loan.Exceptions;
using BankPilot.Loan.Repository;
using BankPilot.Profile.Service;

namespace BankPilot.Loan.Service;

public class LoanApplicationServiceImpl(
    ILoanApplicationRepository applicationRepository,
    ILoanProductRepository productRepository,
    ILoanDocumentRepository documentRepository,
    IProfileService profileService,
    ILoanAccountNumberGenerator accountNumberGenerator,
    IEventPublisher eventPublisher,
    ILoanTransaction transaction) : ILoanApplicationService
{
    public const int MaxAccountNumberAttempts = 10;

    public LoanApplicationResponse CreateApplication(CreateLoanApplicationRequest request)
    {
        var profileId = request.ProfileId!.Value;
        var requestedAmount = request.RequestedAmount!.Value;

        // Throws ProfileNotFoundException (404) when the profile does not exist.
        profileService.GetProfile(profileId);

        var product = productRepository.FindById(request.ProductId!) ?? throw new LoanProductNotFoundException();

        if (requestedAmount < product.MinAmount || requestedAmount > product.MaxAmount)
        {
            throw new InvalidLoanRequestException("requestedAmount must be between "
                + LoanNumbers.Plain(product.MinAmount) + " and " + LoanNumbers.Plain(product.MaxAmount));
        }

        var now = Now();
        var application = new LoanApplication
        {
            ProfileId = profileId,
            ProductId = product.ProductId,
            RequestedAmount = LoanNumbers.Scale2(requestedAmount),
            TenureMonths = request.TenureMonths!.Value,
            Purpose = request.Purpose,
            Status = ApplicationStatus.DRAFT,
            Priority = ApplicationPriority.NORMAL,
            RequiredDocuments = [.. product.RequiredDocuments],
            CreatedAt = now,
            UpdatedAt = now
        };
        return ToResponse(applicationRepository.Save(application));
    }

    public LoanApplicationResponse Submit(Guid applicationId) => transaction.Execute(() =>
    {
        var application = Find(applicationId);
        if (application.Status != ApplicationStatus.DRAFT)
        {
            throw new ApplicationNotDraftException();
        }

        var uploaded = documentRepository.FindDistinctDocumentTypesByApplicationId(applicationId).ToHashSet();
        var missing = application.RequiredDocuments
            .Where(type => !uploaded.Contains(type))
            .Order()
            .Select(type => type.ToString())
            .ToList();
        if (missing.Count > 0)
        {
            throw new DocumentsMissingException(missing);
        }

        application.Status = ApplicationStatus.SUBMITTED;
        application.UpdatedAt = Now();
        var saved = applicationRepository.Save(application);
        PublishStatusChanged(saved);
        return ToResponse(saved);
    });

    public LoanApplicationResponse AdvanceStatus(Guid applicationId) => transaction.Execute(() =>
    {
        var application = Find(applicationId);
        var next = application.Status switch
        {
            ApplicationStatus.SUBMITTED => ApplicationStatus.UNDER_REVIEW,
            ApplicationStatus.UNDER_REVIEW => ApplicationStatus.APPROVED,
            ApplicationStatus.APPROVED => ApplicationStatus.DISBURSED,
            _ => throw new InvalidStatusTransitionException(application.Status.ToString())
        };

        application.Status = next;
        application.UpdatedAt = Now();
        if (next == ApplicationStatus.DISBURSED)
        {
            application.LoanAccountNumber = NewUniqueAccountNumber();
        }

        var saved = applicationRepository.Save(application);
        if (next == ApplicationStatus.DISBURSED)
        {
            // Same transaction: if linking fails the status and account number are rolled back.
            profileService.LinkDisbursedLoan(saved.ProfileId, saved.ApplicationId, saved.LoanAccountNumber!);
        }

        PublishStatusChanged(saved);
        return ToResponse(saved);
    });

    public LoanApplicationResponse Reject(Guid applicationId) => transaction.Execute(() =>
    {
        var application = Find(applicationId);
        if (application.Status != ApplicationStatus.UNDER_REVIEW)
        {
            throw new InvalidStatusTransitionException(application.Status.ToString(),
                ApplicationStatus.REJECTED.ToString());
        }

        application.Status = ApplicationStatus.REJECTED;
        application.UpdatedAt = Now();
        var saved = applicationRepository.Save(application);
        PublishStatusChanged(saved);
        return ToResponse(saved);
    });

    private static DateTime Now()
    {
        var now = DateTime.UtcNow;
        return new DateTime(now.Ticks - now.Ticks % 10, DateTimeKind.Utc);
    }

    private void PublishStatusChanged(LoanApplication application) =>
        eventPublisher.Publish(new ApplicationStatusChangedEvent(application.ApplicationId, application.ProfileId,
            application.Status));

    private LoanApplication Find(Guid applicationId) =>
        applicationRepository.FindById(applicationId) ?? throw new ApplicationNotFoundException();

    private string NewUniqueAccountNumber()
    {
        for (int attempt = 0; attempt < MaxAccountNumberAttempts; attempt++)
        {
            var candidate = accountNumberGenerator.Generate();
            if (!applicationRepository.ExistsByLoanAccountNumber(candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException("Could not generate a unique loan account number");
    }

    private static LoanApplicationResponse ToResponse(LoanApplication application) => new(
        application.ApplicationId, application.ProfileId, application.ProductId, application.RequestedAmount,
        application.TenureMonths, application.Purpose, application.Status, application.LoanAccountNumber,
        [.. application.RequiredDocuments], application.CreatedAt);
}

internal static class LoanNumbers
{
    public static decimal Scale2(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero) + 0.00m;

    /// <summary>BigDecimal.stripTrailingZeros().toPlainString().</summary>
    public static string Plain(decimal value) =>
        (value / 1.0000000000000000000000000000m).ToString(System.Globalization.CultureInfo.InvariantCulture);
}
