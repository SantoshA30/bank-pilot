using BankPilot.Booking.Dto;
using BankPilot.Booking.Entity;
using BankPilot.Booking.Exceptions;
using BankPilot.Booking.Repository;
using BankPilot.Booking.Service;
using BankPilot.Loan.Exceptions;
using BankPilot.Loan.Repository;
using BankPilot.Profile.Service;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using BookingEntity = BankPilot.Booking.Entity.Booking;

namespace BankPilot.Tests.Booking;

internal sealed class FixedTimeProvider(DateTime utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc));
}

internal static class T
{
    public static DateTime Utc(string iso) =>
        DateTime.Parse(iso, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal);
}

public class GeoDistanceTest
{
    [Fact]
    public void KnownDistanceBengaluruToMumbaiIsAbout845Km()
    {
        double km = GeoDistance.HaversineKm(12.9756, 77.6050, 18.9322, 72.8347);
        Assert.InRange(km, 830, 860);
    }

    [Fact]
    public void SamePointHasZeroDistance() =>
        Assert.Equal(0.0, GeoDistance.HaversineKm(12.9756, 77.6050, 12.9756, 77.6050));

    [Fact]
    public void RoundsHalfUpToTwoDecimals()
    {
        Assert.Equal(2.35, GeoDistance.Round2(2.345));
        Assert.Equal(2.34, GeoDistance.Round2(2.344));
    }
}

public class BranchServiceImplTest
{
    private static readonly Branch MgRoad = NewBranch("BR-001", LocationType.BRANCH, "560001", 12.9756, 77.6050);
    private static readonly Branch Atm = NewBranch("BR-003", LocationType.ATM, "560038", 12.9784, 77.6408);
    private static readonly Branch Mumbai = NewBranch("BR-005", LocationType.BRANCH, "400001", 18.9322, 72.8347);

    private readonly IBranchRepository _branchRepository = Substitute.For<IBranchRepository>();
    private readonly BranchServiceImpl _service;

    public BranchServiceImplTest() => _service = new BranchServiceImpl(_branchRepository);

    private static Branch NewBranch(string id, LocationType type, string pinCode, double lat, double lon) => new()
    {
        BranchId = id,
        Name = "Name " + id,
        LocationType = type,
        Address = "Address",
        PinCode = pinCode,
        Latitude = lat,
        Longitude = lon,
        Services = ["Home Loans"],
    };

    [Fact]
    public void CoordinatesWinOverPinCodeAndResultsAreSortedWithinRadius()
    {
        _branchRepository.FindAll().Returns([Mumbai, Atm, MgRoad]);

        var result = _service.Search("400001", 12.9756, 77.6050, 10, null);

        Assert.Equal(["BR-001", "BR-003"], result.Select(r => r.BranchId));
        Assert.Equal(0.0, result[0].DistanceKm);
        Assert.InRange(result[1].DistanceKm, 3.0, 5.0);
    }

    [Fact]
    public void PinCodeFallsBackToThreeCharacterPrefixWhenNoExactMatch()
    {
        _branchRepository.FindByPinCode("560099").Returns([]);
        _branchRepository.FindByPinCodeStartingWith("560").Returns([MgRoad]);
        _branchRepository.FindAll().Returns([MgRoad, Mumbai]);

        var result = _service.Search(" 560099 ", null, null, 10, LocationType.BRANCH);

        Assert.Equal(["BR-001"], result.Select(r => r.BranchId));
    }

    [Fact]
    public void UnresolvablePinCodeReturnsEmptyList()
    {
        _branchRepository.FindByPinCode("1").Returns([]);
        _branchRepository.FindByPinCodeStartingWith("1").Returns([]);

        Assert.Empty(_service.Search("1", null, null, 10, null));
    }

    [Theory]
    [InlineData(null, null, null, 10.0, "Provide pinCode or latitude and longitude")]
    [InlineData("  ", null, null, 10.0, "Provide pinCode or latitude and longitude")]
    [InlineData(null, 12.0, null, 10.0, "latitude and longitude must both be provided")]
    [InlineData(null, null, 77.0, 10.0, "latitude and longitude must both be provided")]
    [InlineData(null, -90.1, 77.0, 10.0, "latitude must be between -90 and 90")]
    [InlineData(null, 12.0, 180.1, 10.0, "longitude must be between -180 and 180")]
    [InlineData(null, double.NaN, 77.0, 10.0, "latitude must be between -90 and 90")]
    [InlineData("560001", null, null, 0.0, "radiusKm must be greater than 0")]
    [InlineData("560001", null, null, double.PositiveInfinity, "radiusKm must be greater than 0")]
    public void InvalidInputIsRejected(string? pin, double? lat, double? lon, double radius, string message)
    {
        var ex = Assert.Throws<InvalidBookingRequestException>(() => _service.Search(pin, lat, lon, radius, null));
        Assert.Equal(message, ex.Message);
    }
}

public class BookingServiceImplTest
{
    private static readonly DateTime Now = T.Utc("2026-12-08T09:00:00Z");
    private static readonly DateTime Slot = T.Utc("2026-12-09T10:00:00Z");
    private static readonly Guid Profile = Guid.NewGuid();

    private readonly IProfileService _profileService = Substitute.For<IProfileService>();
    private readonly ILoanApplicationRepository _loanApplicationRepository = Substitute.For<ILoanApplicationRepository>();
    private readonly IOfficerRepository _officerRepository = Substitute.For<IOfficerRepository>();
    private readonly IOfficerSlotRepository _officerSlotRepository = Substitute.For<IOfficerSlotRepository>();
    private readonly IBookingRepository _bookingRepository = Substitute.For<IBookingRepository>();
    private readonly MeetingLinkGenerator _meetingLinkGenerator = Substitute.For<MeetingLinkGenerator>();
    private readonly BookingServiceImpl _service;

    public BookingServiceImplTest() =>
        _service = new BookingServiceImpl(_profileService, _loanApplicationRepository, _officerRepository,
            _officerSlotRepository, _bookingRepository, _meetingLinkGenerator, new FixedTimeProvider(Now));

    private static CreateBookingRequest Request(BookingMode mode, DateTime slot, Guid? applicationId) =>
        new(Profile, " OFF-101 ", applicationId, mode, slot, "Topic");

    private static Officer NewOfficer() => new() { OfficerId = "OFF-101", BranchId = "BR-001" };

    private void GivenOfficerAndOfferedFreeSlot()
    {
        _officerRepository.FindById("OFF-101").Returns(NewOfficer());
        _officerSlotRepository.ExistsByOfficerIdAndSlotStart("OFF-101", Slot).Returns(true);
        _bookingRepository.ExistsByOfficerIdAndSlotStart("OFF-101", Slot).Returns(false);
        _bookingRepository.SaveAndFlush(Arg.Any<BookingEntity>()).Returns(c => c.Arg<BookingEntity>());
    }

    [Fact]
    public void VideoBookingGetsMeetingLinkAndNoBranch()
    {
        GivenOfficerAndOfferedFreeSlot();
        _meetingLinkGenerator.Generate().Returns("https://meet.bankpilot.example.com/abc-defg-hij");

        var response = _service.Create(Request(BookingMode.VIDEO, Slot, null));

        Assert.Equal(BookingStatus.CONFIRMED, response.Status);
        Assert.Equal("https://meet.bankpilot.example.com/abc-defg-hij", response.MeetingLink);
        Assert.Null(response.BranchId);
        Assert.Equal("OFF-101", response.OfficerId);
    }

    [Fact]
    public void BranchVisitGetsOfficersBranchAndNoMeetingLink()
    {
        GivenOfficerAndOfferedFreeSlot();
        var applicationId = Guid.NewGuid();
        _loanApplicationRepository.ExistsById(applicationId).Returns(true);

        var response = _service.Create(Request(BookingMode.BRANCH_VISIT, Slot, applicationId));

        Assert.Equal("BR-001", response.BranchId);
        Assert.Null(response.MeetingLink);
        Assert.Equal(applicationId, response.ApplicationId);
        _meetingLinkGenerator.DidNotReceive().Generate();
    }

    [Fact]
    public void PastSlotIsRejected()
    {
        var ex = Assert.Throws<InvalidBookingRequestException>(() => _service.Create(Request(BookingMode.VIDEO, Now, null)));
        Assert.Equal("slotStart must be in the future", ex.Message);
    }

    [Fact]
    public void UnknownOfficerAndUnknownApplicationAreNotFound()
    {
        _officerRepository.FindById("OFF-101").Returns((Officer?)null);
        Assert.Throws<OfficerNotFoundException>(() => _service.Create(Request(BookingMode.VIDEO, Slot, null)));

        var applicationId = Guid.NewGuid();
        _officerRepository.FindById("OFF-101").Returns(NewOfficer());
        _loanApplicationRepository.ExistsById(applicationId).Returns(false);
        Assert.Throws<ApplicationNotFoundException>(() => _service.Create(Request(BookingMode.VIDEO, Slot, applicationId)));
    }

    [Fact]
    public void SlotNotOfferedOrAlreadyBookedIsUnavailable()
    {
        _officerRepository.FindById("OFF-101").Returns(NewOfficer());
        _officerSlotRepository.ExistsByOfficerIdAndSlotStart("OFF-101", Slot).Returns(false);
        Assert.Throws<SlotUnavailableException>(() => _service.Create(Request(BookingMode.VIDEO, Slot, null)));

        _officerSlotRepository.ExistsByOfficerIdAndSlotStart("OFF-101", Slot).Returns(true);
        _bookingRepository.ExistsByOfficerIdAndSlotStart("OFF-101", Slot).Returns(true);
        Assert.Throws<SlotUnavailableException>(() => _service.Create(Request(BookingMode.VIDEO, Slot, null)));
        _bookingRepository.DidNotReceive().SaveAndFlush(Arg.Any<BookingEntity>());
    }

    [Fact]
    public void UniqueConstraintViolationFromRaceIsTranslatedToSlotUnavailable()
    {
        GivenOfficerAndOfferedFreeSlot();
        _bookingRepository.SaveAndFlush(Arg.Any<BookingEntity>()).Throws(new DbUpdateException("uk_booking_officer_slot"));

        var ex = Assert.Throws<SlotUnavailableException>(() => _service.Create(Request(BookingMode.BRANCH_VISIT, Slot, null)));
        Assert.Equal("Selected slot is already booked", ex.Message);
    }
}

public class BookingDataSeederTest
{
    private static readonly DateTime Now = T.Utc("2026-12-08T09:30:00Z");

    private readonly IBranchRepository _branchRepository = Substitute.For<IBranchRepository>();
    private readonly IOfficerRepository _officerRepository = Substitute.For<IOfficerRepository>();
    private readonly IOfficerSlotRepository _officerSlotRepository = Substitute.For<IOfficerSlotRepository>();

    private BookingDataSeeder Seeder() =>
        new(_branchRepository, _officerRepository, _officerSlotRepository, new FixedTimeProvider(Now));

    [Fact]
    public void SeedsBranchesOfficersAndFutureSlotsWhenEmpty()
    {
        _branchRepository.Count().Returns(0L);
        List<Branch>? branches = null;
        List<Officer>? officers = null;
        List<OfficerSlot>? slots = null;
        _branchRepository.When(r => r.SaveAll(Arg.Any<IEnumerable<Branch>>())).Do(c => branches = c.Arg<IEnumerable<Branch>>().ToList());
        _officerRepository.When(r => r.SaveAll(Arg.Any<IEnumerable<Officer>>())).Do(c => officers = c.Arg<IEnumerable<Officer>>().ToList());
        _officerSlotRepository.When(r => r.SaveAll(Arg.Any<IEnumerable<OfficerSlot>>())).Do(c => slots = c.Arg<IEnumerable<OfficerSlot>>().ToList());

        Seeder().Seed();

        Assert.NotNull(branches);
        Assert.NotNull(officers);
        Assert.NotNull(slots);
        Assert.Empty(Enum.GetValues<LocationType>().Except(branches.Select(b => b.LocationType)));
        Assert.Contains(branches, b => b.BranchId == "BR-001");
        Assert.Empty(Enum.GetValues<OfficerRole>().Except(officers.Select(o => o.Role)));
        Assert.Empty(Enum.GetValues<ProductCategory>().Except(officers.SelectMany(o => o.Specializations)));
        Assert.Contains(officers, o => o.OfficerId == "OFF-101");
        Assert.Equal(officers.Count * 7 * 7, slots.Count);
        Assert.All(slots, s => Assert.True(s.SlotStart > Now));
        Assert.Contains(slots, s => s.SlotStart == T.Utc("2026-12-09T10:00:00Z"));
        Assert.Contains(slots, s => s.SlotStart == T.Utc("2026-12-15T16:00:00Z"));
    }

    [Fact]
    public void DoesNothingWhenBranchesAlreadyExist()
    {
        _branchRepository.Count().Returns(5L);

        Seeder().Seed();

        _branchRepository.DidNotReceive().SaveAll(Arg.Any<IEnumerable<Branch>>());
        _officerRepository.DidNotReceive().SaveAll(Arg.Any<IEnumerable<Officer>>());
        _officerSlotRepository.DidNotReceive().SaveAll(Arg.Any<IEnumerable<OfficerSlot>>());
    }
}
