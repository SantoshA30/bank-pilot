using System.ComponentModel.DataAnnotations;
using BankPilot.Profile.Entity;

namespace BankPilot.Profile.Dto;

public record CreateProfileRequest(
    [Required(ErrorMessage = "profileType is mandatory")] ProfileType? ProfileType,
    [Required(ErrorMessage = "name is mandatory")]
    [StringLength(255, ErrorMessage = "name must be at most 255 characters")] string? Name,
    [Required(ErrorMessage = "email is mandatory")]
    [JavaEmail(ErrorMessage = "email is invalid")]
    [StringLength(255, ErrorMessage = "email must be at most 255 characters")] string? Email,
    [Required(ErrorMessage = "phone is mandatory")]
    [StringLength(255, ErrorMessage = "phone must be at most 255 characters")] string? Phone)
{
    /// <summary>Excludes email and phone so personal data never reaches logs.</summary>
    public override string ToString() => $"CreateProfileRequest[profileType={ProfileType}]";
}

public record LinkProductRequest(
    [Required(ErrorMessage = "productType is mandatory")] LinkedProductType? ProductType,
    [Required(ErrorMessage = "productNumber is mandatory")]
    [StringLength(255, ErrorMessage = "productNumber must be at most 255 characters")] string? ProductNumber);

public record LinkedProductResponse(
    Guid LinkId,
    Guid ProfileId,
    LinkedProductType ProductType,
    string ProductNumber,
    Guid? ApplicationId,
    LinkedProductStatus Status,
    double Balance,
    string Currency);

public record ProfileResponse(
    Guid ProfileId,
    ProfileType ProfileType,
    string Name,
    string Email,
    string Phone,
    Tier Tier,
    DateTime CreatedAt)
{
    /// <summary>Excludes email and phone so personal data never reaches logs.</summary>
    public override string ToString() => $"ProfileResponse[profileId={ProfileId}, profileType={ProfileType}, tier={Tier}]";
}
