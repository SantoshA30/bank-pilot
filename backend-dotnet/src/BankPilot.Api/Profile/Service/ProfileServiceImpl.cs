using BankPilot.Profile.Dto;
using BankPilot.Profile.Entity;
using BankPilot.Profile.Exceptions;
using BankPilot.Profile.Repository;

namespace BankPilot.Profile.Service;

public class ProfileServiceImpl(IProfileRepository profileRepository, ILinkedProductRepository linkedProductRepository,
    TimeProvider timeProvider) : IProfileService
{
    private const string DefaultCurrency = "INR";

    public Guid CreateCustomerProfile(string name, string email, string phone) =>
        Save(ProfileType.INDIVIDUAL, name, email, phone).ProfileId;

    public ProfileResponse CreateProfile(CreateProfileRequest request) =>
        ToResponse(Save(request.ProfileType!.Value, request.Name!, request.Email!, request.Phone!));

    public ProfileResponse GetProfile(Guid profileId) =>
        ToResponse(profileRepository.FindById(profileId) ?? throw new ProfileNotFoundException());

    public LinkedProductResponse LinkProduct(Guid profileId, LinkProductRequest request) =>
        SaveLink(profileId, request.ProductType!.Value, request.ProductNumber!, null);

    public List<LinkedProductResponse> ListLinkedProducts(Guid profileId, LinkedProductType? productType)
    {
        RequireProfile(profileId);
        var links = productType is null
            ? linkedProductRepository.FindByProfileIdOrderByCreatedAtAsc(profileId)
            : linkedProductRepository.FindByProfileIdAndProductTypeOrderByCreatedAtAsc(profileId, productType.Value);
        return links.Select(ToResponse).ToList();
    }

    public LinkedProductResponse LinkDisbursedLoan(Guid profileId, Guid applicationId, string loanAccountNumber) =>
        SaveLink(profileId, LinkedProductType.LOAN, loanAccountNumber, applicationId);

    private Entity.Profile Save(ProfileType profileType, string name, string email, string phone) =>
        profileRepository.Save(new Entity.Profile
        {
            ProfileType = profileType,
            Name = name,
            Email = email,
            Phone = phone,
            Tier = Tier.STANDARD,
            CreatedAt = Now(),
        });

    private LinkedProductResponse SaveLink(Guid profileId, LinkedProductType productType, string productNumber,
        Guid? applicationId)
    {
        RequireProfile(profileId);
        return ToResponse(linkedProductRepository.Save(new LinkedProduct
        {
            ProfileId = profileId,
            ProductType = productType,
            ProductNumber = productNumber,
            ApplicationId = applicationId,
            Status = LinkedProductStatus.ACTIVE,
            Balance = 0d,
            Currency = DefaultCurrency,
            CreatedAt = Now(),
        }));
    }

    /// <summary>Truncated to microseconds so the value returned on create equals the value read back later.</summary>
    private DateTime Now()
    {
        var utc = timeProvider.GetUtcNow().UtcDateTime;
        return new DateTime(utc.Ticks - utc.Ticks % 10, DateTimeKind.Utc);
    }

    private void RequireProfile(Guid profileId)
    {
        if (!profileRepository.ExistsById(profileId))
        {
            throw new ProfileNotFoundException();
        }
    }

    private static ProfileResponse ToResponse(Entity.Profile profile) =>
        new(profile.ProfileId, profile.ProfileType, profile.Name, profile.Email, profile.Phone, profile.Tier,
            profile.CreatedAt);

    private static LinkedProductResponse ToResponse(LinkedProduct link) =>
        new(link.LinkId, link.ProfileId, link.ProductType, link.ProductNumber, link.ApplicationId, link.Status,
            link.Balance, link.Currency);
}
