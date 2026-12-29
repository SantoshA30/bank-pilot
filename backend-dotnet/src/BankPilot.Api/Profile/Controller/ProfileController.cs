using BankPilot.Profile.Dto;
using BankPilot.Profile.Entity;
using BankPilot.Profile.Service;
using Microsoft.AspNetCore.Mvc;

namespace BankPilot.Profile.Controller;

[ApiController]
[Route("profiles")]
public class ProfileController(IProfileService profileService) : ControllerBase
{
    [HttpPost]
    [Tags("Profiles")]
    public IActionResult CreateProfile([FromBody] CreateProfileRequest request) =>
        StatusCode(StatusCodes.Status201Created, profileService.CreateProfile(request));

    [HttpGet("{profileId}")]
    [Tags("Profiles")]
    public ProfileResponse GetProfile(Guid profileId) => profileService.GetProfile(profileId);

    [HttpGet("{profileId}/linked-products")]
    [Tags("Linked Products")]
    public List<LinkedProductResponse> ListLinkedProducts(Guid profileId, [FromQuery] LinkedProductType? productType) =>
        profileService.ListLinkedProducts(profileId, productType);

    [HttpPost("{profileId}/linked-products")]
    [Tags("Linked Products")]
    public IActionResult LinkProduct(Guid profileId, [FromBody] LinkProductRequest request) =>
        StatusCode(StatusCodes.Status201Created, profileService.LinkProduct(profileId, request));
}
