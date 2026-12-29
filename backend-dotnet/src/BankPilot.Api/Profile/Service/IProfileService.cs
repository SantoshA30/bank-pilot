using BankPilot.Profile.Dto;
using BankPilot.Profile.Entity;

namespace BankPilot.Profile.Service;

public interface IProfileService
{
    Guid CreateCustomerProfile(string name, string email, string phone);

    ProfileResponse CreateProfile(CreateProfileRequest request);

    ProfileResponse GetProfile(Guid profileId);

    LinkedProductResponse LinkProduct(Guid profileId, LinkProductRequest request);

    /// <summary>Lists the links of a profile, optionally filtered by type (a null type means no filter).</summary>
    List<LinkedProductResponse> ListLinkedProducts(Guid profileId, LinkedProductType? productType);

    /// <summary>
    /// Service-level hook for the loan application feature: links a disbursed loan to the profile as a LOAN
    /// product carrying the originating application id. Not exposed over HTTP.
    /// </summary>
    LinkedProductResponse LinkDisbursedLoan(Guid profileId, Guid applicationId, string loanAccountNumber);
}
