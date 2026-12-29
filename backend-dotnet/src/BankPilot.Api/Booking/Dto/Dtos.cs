using System.ComponentModel.DataAnnotations;
using BankPilot.Booking.Entity;

namespace BankPilot.Booking.Dto;

public record BookingResponse(
    Guid BookingId,
    Guid ProfileId,
    string OfficerId,
    Guid? ApplicationId,
    BookingMode Mode,
    DateTime SlotStart,
    BookingStatus Status,
    string? MeetingLink,
    string? BranchId,
    string? Topic);

public record BranchResponse(
    string BranchId,
    string Name,
    LocationType LocationType,
    string Address,
    string PinCode,
    double Latitude,
    double Longitude,
    double DistanceKm,
    string? WorkingHours,
    List<string> Services);

public record CreateBookingRequest(
    [Required(ErrorMessage = "profileId is mandatory")] Guid? ProfileId,
    [Required(ErrorMessage = "officerId is mandatory")]
    [StringLength(255, ErrorMessage = "officerId must be at most 255 characters")] string? OfficerId,
    Guid? ApplicationId,
    [Required(ErrorMessage = "mode is mandatory")] BookingMode? Mode,
    [Required(ErrorMessage = "slotStart is mandatory")] DateTime? SlotStart,
    [StringLength(255, ErrorMessage = "topic must be at most 255 characters")] string? Topic);

public record CreateFeedbackRequest(
    [Required(ErrorMessage = "profileId is mandatory")] Guid? ProfileId,
    [Required(ErrorMessage = "targetType is mandatory")] FeedbackTargetType? TargetType,
    [Required(ErrorMessage = "targetId is mandatory")]
    [StringLength(255, ErrorMessage = "targetId must be at most 255 characters")] string? TargetId,
    [Required(ErrorMessage = "rating is mandatory")]
    [Range(1, 5, ErrorMessage = "rating must be between 1 and 5")] int? Rating,
    [StringLength(1000, ErrorMessage = "comment must be at most 1000 characters")] string? Comment);

public record FeedbackResponse(
    Guid FeedbackId,
    Guid ProfileId,
    FeedbackTargetType TargetType,
    string TargetId,
    int Rating,
    string? Comment,
    DateTime CreatedAt);

public record OfficerResponse(
    string OfficerId,
    string Name,
    OfficerRole Role,
    List<ProductCategory> Specializations,
    string BranchId,
    string? BranchName,
    string Email,
    string Phone,
    List<DateTime> AvailableSlots);
