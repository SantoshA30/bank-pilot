using BankPilot.Booking.Entity;
using BankPilot.Data;
using Microsoft.EntityFrameworkCore;
using BookingEntity = BankPilot.Booking.Entity.Booking;

namespace BankPilot.Booking.Repository;

public interface IBookingRepository
{
    bool ExistsByOfficerIdAndSlotStart(string officerId, DateTime slotStart);

    BookingEntity SaveAndFlush(BookingEntity booking);
}

public interface IBranchRepository
{
    long Count();

    List<Branch> FindAll();

    List<Branch> FindAllById(IEnumerable<string> ids);

    List<Branch> FindByPinCode(string pinCode);

    List<Branch> FindByPinCodeStartingWith(string prefix);

    void SaveAll(IEnumerable<Branch> branches);
}

public interface IFeedbackRepository
{
    Feedback Save(Feedback feedback);
}

public interface IOfficerRepository
{
    Officer? FindById(string officerId);

    List<Officer> FindAllByOrderByOfficerIdAsc();

    List<Officer> FindByBranchIdOrderByOfficerIdAsc(string branchId);

    void SaveAll(IEnumerable<Officer> officers);
}

public interface IOfficerSlotRepository
{
    bool ExistsByOfficerIdAndSlotStart(string officerId, DateTime slotStart);

    /// <summary>Slots after <paramref name="from"/> of the given officers that have no booking yet, in ascending order.</summary>
    List<OfficerSlot> FindAvailable(IReadOnlyCollection<string> officerIds, DateTime from);

    void SaveAll(IEnumerable<OfficerSlot> slots);
}

public class BookingRepository(BankPilotDbContext db) : IBookingRepository
{
    public bool ExistsByOfficerIdAndSlotStart(string officerId, DateTime slotStart) =>
        db.Set<BookingEntity>().Any(b => b.OfficerId == officerId && b.SlotStart == slotStart);

    public BookingEntity SaveAndFlush(BookingEntity booking)
    {
        db.Set<BookingEntity>().Add(booking);
        db.SaveChanges();
        return booking;
    }
}

public class BranchRepository(BankPilotDbContext db) : IBranchRepository
{
    public long Count() => db.Set<Branch>().LongCount();

    public List<Branch> FindAll() => db.Set<Branch>().AsNoTracking().ToList();

    public List<Branch> FindAllById(IEnumerable<string> ids)
    {
        var list = ids.ToList();
        return db.Set<Branch>().AsNoTracking().Where(b => list.Contains(b.BranchId)).ToList();
    }

    public List<Branch> FindByPinCode(string pinCode) =>
        db.Set<Branch>().AsNoTracking().Where(b => b.PinCode == pinCode).ToList();

    public List<Branch> FindByPinCodeStartingWith(string prefix) =>
        db.Set<Branch>().AsNoTracking().Where(b => b.PinCode.StartsWith(prefix)).ToList();

    public void SaveAll(IEnumerable<Branch> branches)
    {
        db.Set<Branch>().AddRange(branches);
        db.SaveChanges();
    }
}

public class FeedbackRepository(BankPilotDbContext db) : IFeedbackRepository
{
    public Feedback Save(Feedback feedback)
    {
        db.Set<Feedback>().Add(feedback);
        db.SaveChanges();
        return feedback;
    }
}

public class OfficerRepository(BankPilotDbContext db) : IOfficerRepository
{
    public Officer? FindById(string officerId) => db.Set<Officer>().AsNoTracking().FirstOrDefault(o => o.OfficerId == officerId);

    public List<Officer> FindAllByOrderByOfficerIdAsc() =>
        db.Set<Officer>().AsNoTracking().ToList().OrderBy(o => o.OfficerId, StringComparer.Ordinal).ToList();

    public List<Officer> FindByBranchIdOrderByOfficerIdAsc(string branchId) =>
        db.Set<Officer>().AsNoTracking().Where(o => o.BranchId == branchId).ToList()
            .OrderBy(o => o.OfficerId, StringComparer.Ordinal).ToList();

    public void SaveAll(IEnumerable<Officer> officers)
    {
        db.Set<Officer>().AddRange(officers);
        db.SaveChanges();
    }
}

public class OfficerSlotRepository(BankPilotDbContext db) : IOfficerSlotRepository
{
    public bool ExistsByOfficerIdAndSlotStart(string officerId, DateTime slotStart) =>
        db.Set<OfficerSlot>().Any(s => s.OfficerId == officerId && s.SlotStart == slotStart);

    public List<OfficerSlot> FindAvailable(IReadOnlyCollection<string> officerIds, DateTime from)
    {
        var ids = officerIds.ToList();
        return db.Set<OfficerSlot>().AsNoTracking()
            .Where(s => ids.Contains(s.OfficerId) && s.SlotStart > from
                && !db.Set<BookingEntity>().Any(b => b.OfficerId == s.OfficerId && b.SlotStart == s.SlotStart))
            .ToList()
            .OrderBy(s => s.SlotStart)
            .ToList();
    }

    public void SaveAll(IEnumerable<OfficerSlot> slots)
    {
        db.Set<OfficerSlot>().AddRange(slots);
        db.SaveChanges();
    }
}
