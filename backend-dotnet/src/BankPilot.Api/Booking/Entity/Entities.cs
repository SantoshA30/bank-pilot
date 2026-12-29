namespace BankPilot.Booking.Entity;

/// <summary>
/// A confirmed consultation. The unique constraint on (officer, slot) is the source of truth that stops two
/// customers from booking the same slot, even when requests race.
/// </summary>
public class Booking
{
    public Guid BookingId { get; set; } = Guid.NewGuid();

    /// <summary>Plain column: the booking capability does not link to profile entities.</summary>
    public Guid ProfileId { get; set; }

    public string OfficerId { get; set; } = null!;

    public Guid? ApplicationId { get; set; }

    public BookingMode Mode { get; set; }

    public DateTime SlotStart { get; set; }

    public BookingStatus Status { get; set; }

    public string? MeetingLink { get; set; }

    public string? BranchId { get; set; }

    public string? Topic { get; set; }
}

/// <summary>A bank location (branch, ATM or partner office) that can be searched by pin code or coordinates.</summary>
public class Branch
{
    public string BranchId { get; set; } = null!;

    public string Name { get; set; } = null!;

    public LocationType LocationType { get; set; }

    public string Address { get; set; } = null!;

    public string PinCode { get; set; } = null!;

    public double Latitude { get; set; }

    public double Longitude { get; set; }

    public string? WorkingHours { get; set; }

    public List<string> Services { get; set; } = [];
}

/// <summary>A customer rating of AI guidance or of an officer consultation.</summary>
public class Feedback
{
    public Guid FeedbackId { get; set; } = Guid.NewGuid();

    public Guid ProfileId { get; set; }

    public FeedbackTargetType TargetType { get; set; }

    public string TargetId { get; set; } = null!;

    public int Rating { get; set; }

    public string? Comment { get; set; }

    public DateTime CreatedAt { get; set; }
}

/// <summary>A relationship manager or loan officer who works from a branch and offers bookable slots.</summary>
public class Officer
{
    public string OfficerId { get; set; } = null!;

    public string Name { get; set; } = null!;

    public OfficerRole Role { get; set; }

    public List<ProductCategory> Specializations { get; set; } = [];

    public string BranchId { get; set; } = null!;

    public string Email { get; set; } = null!;

    public string Phone { get; set; } = null!;
}

/// <summary>One bookable time slot offered by an officer. It is available while no booking exists for it.</summary>
public class OfficerSlot
{
    public OfficerSlot()
    {
    }

    public OfficerSlot(string officerId, DateTime slotStart)
    {
        OfficerId = officerId;
        SlotStart = slotStart;
    }

    public Guid SlotId { get; set; } = Guid.NewGuid();

    public string OfficerId { get; set; } = null!;

    public DateTime SlotStart { get; set; }
}
