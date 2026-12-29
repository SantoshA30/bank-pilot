using BankPilot.Booking.Dto;
using BankPilot.Booking.Entity;
using BankPilot.Booking.Service;
using Microsoft.AspNetCore.Mvc;

namespace BankPilot.Booking.Controller;

[ApiController]
[Route("bookings")]
public class BookingController(IBookingService bookingService) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status201Created)]
    public IActionResult CreateBooking([FromBody] CreateBookingRequest request) =>
        StatusCode(StatusCodes.Status201Created, bookingService.Create(request));
}

[ApiController]
[Route("branches")]
public class BranchController(IBranchService branchService) : ControllerBase
{
    /// <summary>Provide either pinCode, or latitude and longitude (coordinates win when both are given).</summary>
    [HttpGet]
    public List<BranchResponse> ListBranches([FromQuery] string? pinCode, [FromQuery] double? latitude,
        [FromQuery] double? longitude, [FromQuery] double radiusKm = 10, [FromQuery] LocationType? locationType = null) =>
        branchService.Search(pinCode, latitude, longitude, radiusKm, locationType);
}

[ApiController]
[Route("feedback")]
public class FeedbackController(IFeedbackService feedbackService) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<FeedbackResponse>(StatusCodes.Status201Created)]
    public IActionResult SubmitFeedback([FromBody] CreateFeedbackRequest request) =>
        StatusCode(StatusCodes.Status201Created, feedbackService.Submit(request));
}

[ApiController]
[Route("officers")]
public class OfficerController(IOfficerService officerService) : ControllerBase
{
    [HttpGet]
    public List<OfficerResponse> ListOfficers([FromQuery] ProductCategory? productCategory,
        [FromQuery] string? branchId) => officerService.List(productCategory, branchId);
}
