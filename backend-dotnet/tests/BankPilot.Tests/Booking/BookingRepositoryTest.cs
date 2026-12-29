using BankPilot.Booking.Entity;
using BankPilot.Booking.Repository;
using BankPilot.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using BookingEntity = BankPilot.Booking.Entity.Booking;

namespace BankPilot.Tests.Booking;

public sealed class BookingRepositoryTest : IDisposable
{
    private static readonly DateTime Now = T.Utc("2026-12-08T09:00:00Z");
    private static readonly DateTime Past = T.Utc("2026-12-07T10:00:00Z");
    private static readonly DateTime Booked = T.Utc("2026-12-09T10:00:00Z");
    private static readonly DateTime Free = T.Utc("2026-12-09T11:00:00Z");

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly BankPilotDbContext _db;

    public BookingRepositoryTest()
    {
        _connection.Open();
        _db = new BankPilotDbContext(new DbContextOptionsBuilder<BankPilotDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private static BookingEntity NewBooking(string officerId, DateTime slot) => new()
    {
        ProfileId = Guid.NewGuid(),
        OfficerId = officerId,
        Mode = BookingMode.VIDEO,
        SlotStart = slot,
        Status = BookingStatus.CONFIRMED,
    };

    [Fact]
    public void SecondBookingOfSameOfficerSlotViolatesUniqueConstraint()
    {
        var repo = new BookingRepository(_db);
        repo.SaveAndFlush(NewBooking("OFF-1", Booked));
        // Same slot for another officer is fine.
        Assert.NotNull(repo.SaveAndFlush(NewBooking("OFF-2", Booked)));

        Assert.Throws<DbUpdateException>(() => repo.SaveAndFlush(NewBooking("OFF-1", Booked)));
    }

    [Fact]
    public void AvailabilityExcludesBookedAndPastSlotsAndIsAscending()
    {
        var slots = new OfficerSlotRepository(_db);
        slots.SaveAll([new OfficerSlot("OFF-1", Free), new OfficerSlot("OFF-1", Booked),
            new OfficerSlot("OFF-1", Past), new OfficerSlot("OFF-2", Booked)]);
        new BookingRepository(_db).SaveAndFlush(NewBooking("OFF-1", Booked));

        var available = slots.FindAvailable(["OFF-1", "OFF-2"], Now);

        Assert.Equal([("OFF-2", Booked), ("OFF-1", Free)], available.Select(s => (s.OfficerId, s.SlotStart)));
        Assert.True(slots.ExistsByOfficerIdAndSlotStart("OFF-1", Free));
        Assert.False(slots.ExistsByOfficerIdAndSlotStart("OFF-2", Free));
    }
}
