using BankPilot.Profile.Dto;
using BankPilot.Profile.Entity;
using BankPilot.Profile.Exceptions;
using BankPilot.Profile.Repository;
using BankPilot.Profile.Service;
using NSubstitute;
using ProfileEntity = BankPilot.Profile.Entity.Profile;

namespace BankPilot.Tests.Profile;

public class ProfileServiceImplTests
{
    private readonly IProfileRepository _profileRepository = Substitute.For<IProfileRepository>();
    private readonly ILinkedProductRepository _linkedProductRepository = Substitute.For<ILinkedProductRepository>();
    private readonly ProfileServiceImpl _service;

    public ProfileServiceImplTests()
    {
        _service = new ProfileServiceImpl(_profileRepository, _linkedProductRepository, TimeProvider.System);
    }

    private void StubProfileSaveWithId(Guid id) =>
        _profileRepository.Save(Arg.Any<ProfileEntity>()).Returns(call =>
        {
            var p = call.Arg<ProfileEntity>();
            p.ProfileId = id;
            return p;
        });

    private void StubLinkSave(Guid linkId) =>
        _linkedProductRepository.Save(Arg.Any<LinkedProduct>()).Returns(call =>
        {
            var l = call.Arg<LinkedProduct>();
            l.LinkId = linkId;
            return l;
        });

    private static ProfileEntity ProfileEntityOf(Guid id) => new()
    {
        ProfileId = id,
        ProfileType = ProfileType.SMALL_BUSINESS,
        Name = "Sharma Traders",
        Email = "traders@example.com",
        Phone = "+911234567890",
        Tier = Tier.PREMIUM,
        CreatedAt = new DateTime(2026, 12, 7, 10, 15, 30, DateTimeKind.Utc),
    };

    private static LinkedProduct LinkEntity(Guid profileId, LinkedProductType type, string number) => new()
    {
        LinkId = Guid.NewGuid(),
        ProfileId = profileId,
        ProductType = type,
        ProductNumber = number,
        Status = LinkedProductStatus.CLOSED,
        Balance = 250000.5,
        Currency = "USD",
        CreatedAt = DateTime.UtcNow,
    };

    [Fact]
    public void CreatesIndividualStandardProfileAndReturnsItsId()
    {
        var id = Guid.NewGuid();
        StubProfileSaveWithId(id);

        var result = _service.CreateCustomerProfile("Priya", "priya@example.com", "+91");

        Assert.Equal(id, result);
        _profileRepository.Received(1).Save(Arg.Is<ProfileEntity>(p =>
            p.ProfileType == ProfileType.INDIVIDUAL && p.Tier == Tier.STANDARD && p.Name == "Priya"
            && p.Email == "priya@example.com" && p.Phone == "+91" && p.CreatedAt <= DateTime.UtcNow));
    }

    [Fact]
    public void CreateProfileAppliesStandardTierAndMapsEveryField()
    {
        var id = Guid.NewGuid();
        StubProfileSaveWithId(id);
        var before = DateTime.UtcNow.AddTicks(-10);

        var response = _service.CreateProfile(
            new CreateProfileRequest(ProfileType.JOINT, "Priya and Rahul", "joint@example.com", "+9100"));

        Assert.Equal(id, response.ProfileId);
        Assert.Equal(ProfileType.JOINT, response.ProfileType);
        Assert.Equal("Priya and Rahul", response.Name);
        Assert.Equal("joint@example.com", response.Email);
        Assert.Equal("+9100", response.Phone);
        Assert.Equal(Tier.STANDARD, response.Tier);
        Assert.InRange(response.CreatedAt, before, DateTime.UtcNow);
        Assert.Equal(DateTimeKind.Utc, response.CreatedAt.Kind);
    }

    [Fact]
    public void GetProfileReturnsMappedProfile()
    {
        var id = Guid.NewGuid();
        _profileRepository.FindById(id).Returns(ProfileEntityOf(id));

        var response = _service.GetProfile(id);

        Assert.Equal(id, response.ProfileId);
        Assert.Equal(ProfileType.SMALL_BUSINESS, response.ProfileType);
        Assert.Equal("Sharma Traders", response.Name);
        Assert.Equal(Tier.PREMIUM, response.Tier);
        Assert.Equal(new DateTime(2026, 12, 7, 10, 15, 30, DateTimeKind.Utc), response.CreatedAt);
    }

    [Fact]
    public void GetProfileThrowsNotFoundForUnknownId()
    {
        var ex = Assert.Throws<ProfileNotFoundException>(() => _service.GetProfile(Guid.NewGuid()));

        Assert.Equal("Profile not found", ex.Message);
        Assert.Equal("NOT_FOUND", ex.Code);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, ex.Status);
    }

    [Fact]
    public void LinkProductAppliesManualDefaults()
    {
        var profileId = Guid.NewGuid();
        var linkId = Guid.NewGuid();
        _profileRepository.ExistsById(profileId).Returns(true);
        StubLinkSave(linkId);

        var response = _service.LinkProduct(profileId, new LinkProductRequest(LinkedProductType.ACCOUNT, "AC-001"));

        _linkedProductRepository.Received(1).Save(Arg.Is<LinkedProduct>(l => l.ProfileId == profileId));
        Assert.Equal(linkId, response.LinkId);
        Assert.Equal(profileId, response.ProfileId);
        Assert.Equal(LinkedProductType.ACCOUNT, response.ProductType);
        Assert.Equal("AC-001", response.ProductNumber);
        Assert.Null(response.ApplicationId);
        Assert.Equal(LinkedProductStatus.ACTIVE, response.Status);
        Assert.Equal(0d, response.Balance);
        Assert.Equal("INR", response.Currency);
    }

    [Fact]
    public void LinkProductForUnknownProfileThrowsNotFoundAndSavesNothing()
    {
        _profileRepository.ExistsById(Arg.Any<Guid>()).Returns(false);

        Assert.Throws<ProfileNotFoundException>(() =>
            _service.LinkProduct(Guid.NewGuid(), new LinkProductRequest(LinkedProductType.CARD, "CD-1")));
        _linkedProductRepository.DidNotReceive().Save(Arg.Any<LinkedProduct>());
    }

    [Fact]
    public void LinkingTheSameProductNumberTwiceSucceeds()
    {
        var profileId = Guid.NewGuid();
        _profileRepository.ExistsById(profileId).Returns(true);
        StubLinkSave(Guid.NewGuid());
        var request = new LinkProductRequest(LinkedProductType.ACCOUNT, "DUP-1");

        _service.LinkProduct(profileId, request);
        _service.LinkProduct(profileId, request);

        _linkedProductRepository.Received(2).Save(Arg.Any<LinkedProduct>());
    }

    [Fact]
    public void ListWithoutFilterReturnsAllMappedLinks()
    {
        var profileId = Guid.NewGuid();
        var account = LinkEntity(profileId, LinkedProductType.ACCOUNT, "AC-1");
        var loan = LinkEntity(profileId, LinkedProductType.LOAN, "LN-1");
        loan.ApplicationId = Guid.NewGuid();
        _profileRepository.ExistsById(profileId).Returns(true);
        _linkedProductRepository.FindByProfileIdOrderByCreatedAtAsc(profileId).Returns([account, loan]);

        var result = _service.ListLinkedProducts(profileId, null);

        Assert.Equal(2, result.Count);
        Assert.Equal("AC-1", result[0].ProductNumber);
        Assert.Equal(LinkedProductStatus.CLOSED, result[0].Status);
        Assert.Equal(250000.5, result[0].Balance);
        Assert.Equal("USD", result[0].Currency);
        Assert.Equal(loan.ApplicationId, result[1].ApplicationId);
        _linkedProductRepository.DidNotReceiveWithAnyArgs().FindByProfileIdAndProductTypeOrderByCreatedAtAsc(default, default);
    }

    [Fact]
    public void ListWithFilterUsesTheTypedQuery()
    {
        var profileId = Guid.NewGuid();
        _profileRepository.ExistsById(profileId).Returns(true);
        _linkedProductRepository.FindByProfileIdAndProductTypeOrderByCreatedAtAsc(profileId, LinkedProductType.LOAN)
            .Returns([LinkEntity(profileId, LinkedProductType.LOAN, "LN-1")]);

        var result = _service.ListLinkedProducts(profileId, LinkedProductType.LOAN);

        Assert.Equal(["LN-1"], result.Select(r => r.ProductNumber));
        _linkedProductRepository.DidNotReceiveWithAnyArgs().FindByProfileIdOrderByCreatedAtAsc(default);
    }

    [Fact]
    public void ListReturnsEmptyListWhenProfileHasNoLinks()
    {
        var profileId = Guid.NewGuid();
        _profileRepository.ExistsById(profileId).Returns(true);
        _linkedProductRepository.FindByProfileIdOrderByCreatedAtAsc(profileId).Returns([]);

        Assert.Empty(_service.ListLinkedProducts(profileId, null));
    }

    [Fact]
    public void ListForUnknownProfileThrowsNotFoundWithoutQueryingLinks()
    {
        _profileRepository.ExistsById(Arg.Any<Guid>()).Returns(false);

        Assert.Throws<ProfileNotFoundException>(() =>
            _service.ListLinkedProducts(Guid.NewGuid(), LinkedProductType.CARD));
        Assert.Empty(_linkedProductRepository.ReceivedCalls());
    }

    [Fact]
    public void LinkDisbursedLoanCreatesActiveLoanLinkCarryingTheApplicationId()
    {
        var profileId = Guid.NewGuid();
        var applicationId = Guid.NewGuid();
        _profileRepository.ExistsById(profileId).Returns(true);
        StubLinkSave(Guid.NewGuid());

        var response = _service.LinkDisbursedLoan(profileId, applicationId, "LN-2024-000456");

        Assert.Equal(LinkedProductType.LOAN, response.ProductType);
        Assert.Equal("LN-2024-000456", response.ProductNumber);
        Assert.Equal(applicationId, response.ApplicationId);
        Assert.Equal(LinkedProductStatus.ACTIVE, response.Status);
        Assert.Equal("INR", response.Currency);
    }

    [Fact]
    public void LinkDisbursedLoanForUnknownProfileThrowsNotFound()
    {
        _profileRepository.ExistsById(Arg.Any<Guid>()).Returns(false);

        Assert.Throws<ProfileNotFoundException>(() =>
            _service.LinkDisbursedLoan(Guid.NewGuid(), Guid.NewGuid(), "LN-1"));
        _linkedProductRepository.DidNotReceive().Save(Arg.Any<LinkedProduct>());
    }
}
