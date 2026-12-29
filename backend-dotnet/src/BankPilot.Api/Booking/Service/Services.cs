using System.Security.Cryptography;
using System.Text;
using BankPilot.Booking.Dto;
using BankPilot.Booking.Entity;
using BankPilot.Booking.Exceptions;
using BankPilot.Booking.Repository;
using BankPilot.Loan.Exceptions;
using BankPilot.Loan.Repository;
using BankPilot.Profile.Service;
using BookingEntity = BankPilot.Booking.Entity.Booking;

namespace BankPilot.Booking.Service;

public interface IBookingService
{
    /// <summary>
    /// Confirms a consultation. Fails with 400 for a past slot, 404 for an unknown profile, officer or
    /// application, and 409 SLOT_UNAVAILABLE when the slot is not offered or already booked (also when a
    /// concurrent request wins the race).
    /// </summary>
    BookingResponse Create(CreateBookingRequest request);
}

public interface IBranchService
{
    /// <summary>
    /// Finds locations around a pin code or coordinates, sorted by distance. Coordinates win over the pin code
    /// when both are supplied. <paramref name="locationType"/> may be null (no filter).
    /// </summary>
    List<BranchResponse> Search(string? pinCode, double? latitude, double? longitude, double radiusKm,
        LocationType? locationType);
}

public interface IFeedbackService
{
    /// <summary>Records a rating for an existing profile; fails with 404 when the profile is unknown.</summary>
    FeedbackResponse Submit(CreateFeedbackRequest request);
}

public interface IOfficerService
{
    /// <summary>Lists officers ordered by id; both filters are optional (null means no filter) and combine with AND.</summary>
    List<OfficerResponse> List(ProductCategory? productCategory, string? branchId);
}

/// <summary>Great-circle distance helper.</summary>
public static class GeoDistance
{
    private const double EarthRadiusKm = 6371.0;

    /// <summary>Haversine distance in kilometres between two coordinates given in degrees.</summary>
    public static double HaversineKm(double lat1, double lon1, double lat2, double lon2)
    {
        double dLat = ToRadians(lat2 - lat1);
        double dLon = ToRadians(lon2 - lon1);
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
            + Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * EarthRadiusKm * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));
    }

    /// <summary>Rounds a distance to 2 decimals, half up.</summary>
    public static double Round2(double km) =>
        (double)decimal.Round((decimal)km, 2, MidpointRounding.AwayFromZero);

    private static double ToRadians(double degrees) => degrees * Math.PI / 180.0;
}

/// <summary>Produces demo video meeting links of the form <c>https://meet.bankpilot.example.com/abc-defg-hij</c>.</summary>
public class MeetingLinkGenerator
{
    private const string BaseUrl = "https://meet.bankpilot.example.com/";
    private const string Letters = "abcdefghijklmnopqrstuvwxyz";

    public virtual string Generate() => BaseUrl + Part(3) + "-" + Part(4) + "-" + Part(3);

    private static string Part(int length)
    {
        var builder = new StringBuilder(length);
        for (int i = 0; i < length; i++)
        {
            builder.Append(Letters[RandomNumberGenerator.GetInt32(Letters.Length)]);
        }
        return builder.ToString();
    }
}

public class BookingServiceImpl(
    IProfileService profileService,
    ILoanApplicationRepository loanApplicationRepository,
    IOfficerRepository officerRepository,
    IOfficerSlotRepository officerSlotRepository,
    IBookingRepository bookingRepository,
    MeetingLinkGenerator meetingLinkGenerator,
    TimeProvider clock) : IBookingService
{
    public BookingResponse Create(CreateBookingRequest request)
    {
        var slotStart = ToUtc(request.SlotStart!.Value);
        if (slotStart <= clock.GetUtcNow().UtcDateTime)
        {
            throw new InvalidBookingRequestException("slotStart must be in the future");
        }

        var profileId = request.ProfileId!.Value;
        profileService.GetProfile(profileId);
        var officer = officerRepository.FindById(request.OfficerId!.Trim())
            ?? throw new OfficerNotFoundException();
        if (request.ApplicationId != null && !loanApplicationRepository.ExistsById(request.ApplicationId.Value))
        {
            throw new ApplicationNotFoundException();
        }

        string officerId = officer.OfficerId;
        if (!officerSlotRepository.ExistsByOfficerIdAndSlotStart(officerId, slotStart)
            || bookingRepository.ExistsByOfficerIdAndSlotStart(officerId, slotStart))
        {
            throw new SlotUnavailableException();
        }

        var booking = new BookingEntity
        {
            ProfileId = profileId,
            OfficerId = officerId,
            ApplicationId = request.ApplicationId,
            Mode = request.Mode!.Value,
            SlotStart = slotStart,
            Status = BookingStatus.CONFIRMED,
            Topic = request.Topic,
        };
        if (request.Mode == BookingMode.VIDEO)
        {
            booking.MeetingLink = meetingLinkGenerator.Generate();
        }
        else
        {
            booking.BranchId = officer.BranchId;
        }
        return ToResponse(SaveOrTranslateRace(booking));
    }

    private static DateTime ToUtc(DateTime value) =>
        value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value.ToUniversalTime();

    /// <summary>The unique (officer, slot) constraint decides races: the loser is reported as an unavailable slot.</summary>
    private BookingEntity SaveOrTranslateRace(BookingEntity booking)
    {
        try
        {
            return bookingRepository.SaveAndFlush(booking);
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException ex)
            when (ex is not Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
        {
            throw new SlotUnavailableException();
        }
    }

    private static BookingResponse ToResponse(BookingEntity booking) =>
        new(booking.BookingId, booking.ProfileId, booking.OfficerId, booking.ApplicationId, booking.Mode,
            booking.SlotStart, booking.Status, booking.MeetingLink, booking.BranchId, booking.Topic);
}

public class BranchServiceImpl(IBranchRepository branchRepository) : IBranchService
{
    private const int PinPrefixLength = 3;

    public List<BranchResponse> Search(string? pinCode, double? latitude, double? longitude, double radiusKm,
        LocationType? locationType)
    {
        ValidateCoordinates(latitude, longitude);
        if (!(radiusKm > 0) || double.IsInfinity(radiusKm))
        {
            throw new InvalidBookingRequestException("radiusKm must be greater than 0");
        }

        bool hasPinCode = !string.IsNullOrWhiteSpace(pinCode);
        if (latitude == null && !hasPinCode)
        {
            throw new InvalidBookingRequestException("Provide pinCode or latitude and longitude");
        }

        (double Lat, double Lon)? origin = latitude != null
            ? (latitude.Value, longitude!.Value)
            : OriginFromPinCode(pinCode!.Trim());
        if (origin == null)
        {
            return [];
        }

        var (originLat, originLon) = origin.Value;
        return branchRepository.FindAll()
            .Select(branch => (Branch: branch,
                DistanceKm: GeoDistance.HaversineKm(originLat, originLon, branch.Latitude, branch.Longitude)))
            .Where(l => l.DistanceKm <= radiusKm)
            .Where(l => locationType == null || l.Branch.LocationType == locationType)
            .Select(l => ToResponse(l.Branch, GeoDistance.Round2(l.DistanceKm)))
            .OrderBy(r => r.DistanceKm)
            .ThenBy(r => r.BranchId, StringComparer.Ordinal)
            .ToList();
    }

    private static void ValidateCoordinates(double? latitude, double? longitude)
    {
        if ((latitude == null) != (longitude == null))
        {
            throw new InvalidBookingRequestException("latitude and longitude must both be provided");
        }
        if (latitude == null)
        {
            return;
        }
        if (!double.IsFinite(latitude.Value) || latitude < -90 || latitude > 90)
        {
            throw new InvalidBookingRequestException("latitude must be between -90 and 90");
        }
        if (!double.IsFinite(longitude!.Value) || longitude < -180 || longitude > 180)
        {
            throw new InvalidBookingRequestException("longitude must be between -180 and 180");
        }
    }

    /// <summary>Centroid of the locations with this exact pin code, else of those sharing its first 3 characters.</summary>
    private (double Lat, double Lon)? OriginFromPinCode(string pinCode)
    {
        var matches = branchRepository.FindByPinCode(pinCode);
        if (matches.Count == 0)
        {
            string prefix = pinCode[..Math.Min(PinPrefixLength, pinCode.Length)];
            matches = branchRepository.FindByPinCodeStartingWith(prefix);
        }
        if (matches.Count == 0)
        {
            return null;
        }
        return (matches.Average(b => b.Latitude), matches.Average(b => b.Longitude));
    }

    private static BranchResponse ToResponse(Branch branch, double distanceKm) =>
        new(branch.BranchId, branch.Name, branch.LocationType, branch.Address, branch.PinCode, branch.Latitude,
            branch.Longitude, distanceKm, branch.WorkingHours, [.. branch.Services]);
}

public class FeedbackServiceImpl(
    IProfileService profileService,
    IFeedbackRepository feedbackRepository,
    TimeProvider clock) : IFeedbackService
{
    public FeedbackResponse Submit(CreateFeedbackRequest request)
    {
        var profileId = request.ProfileId!.Value;
        profileService.GetProfile(profileId);
        var now = clock.GetUtcNow().UtcDateTime;
        var feedback = new Feedback
        {
            ProfileId = profileId,
            TargetType = request.TargetType!.Value,
            TargetId = request.TargetId!.Trim(),
            Rating = request.Rating!.Value,
            Comment = request.Comment,
            // Microsecond precision, like the Java Instant truncation
            CreatedAt = new DateTime(now.Ticks - now.Ticks % 10, DateTimeKind.Utc),
        };
        var saved = feedbackRepository.Save(feedback);
        return new FeedbackResponse(saved.FeedbackId, saved.ProfileId, saved.TargetType, saved.TargetId,
            saved.Rating, saved.Comment, saved.CreatedAt);
    }
}

public class OfficerServiceImpl(
    IOfficerRepository officerRepository,
    IBranchRepository branchRepository,
    IOfficerSlotRepository officerSlotRepository,
    TimeProvider clock) : IOfficerService
{
    public List<OfficerResponse> List(ProductCategory? productCategory, string? branchId)
    {
        bool hasBranch = !string.IsNullOrWhiteSpace(branchId);
        var officers = (hasBranch
                ? officerRepository.FindByBranchIdOrderByOfficerIdAsc(branchId!.Trim())
                : officerRepository.FindAllByOrderByOfficerIdAsc())
            .Where(o => productCategory == null || o.Specializations.Contains(productCategory.Value))
            .ToList();
        if (officers.Count == 0)
        {
            return [];
        }

        var branchNames = branchRepository.FindAllById(officers.Select(o => o.BranchId).Distinct().ToList())
            .ToDictionary(b => b.BranchId, b => b.Name);
        var officerIds = officers.Select(o => o.OfficerId).ToList();
        var slots = new Dictionary<string, List<DateTime>>();
        foreach (var slot in officerSlotRepository.FindAvailable(officerIds, clock.GetUtcNow().UtcDateTime))
        {
            if (!slots.TryGetValue(slot.OfficerId, out var list))
            {
                slots[slot.OfficerId] = list = [];
            }
            list.Add(slot.SlotStart);
        }

        return officers
            .Select(o => new OfficerResponse(o.OfficerId, o.Name, o.Role, [.. o.Specializations], o.BranchId,
                branchNames.GetValueOrDefault(o.BranchId), o.Email, o.Phone,
                slots.GetValueOrDefault(o.OfficerId) ?? []))
            .ToList();
    }
}
