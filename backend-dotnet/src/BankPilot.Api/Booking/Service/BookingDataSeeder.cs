using BankPilot.Booking.Entity;
using BankPilot.Booking.Repository;
using BankPilot.Common;

namespace BankPilot.Booking.Service;

/// <summary>
/// Seeds demo branches, officers and bookable slots at start-up; does nothing when branches already exist.
/// Slots are generated relative to the current date: hourly 10:00 to 16:00 UTC on each of the next 7 days,
/// starting tomorrow, so seeded slots are never in the past.
/// </summary>
public class BookingDataSeeder(
    IBranchRepository branchRepository,
    IOfficerRepository officerRepository,
    IOfficerSlotRepository officerSlotRepository,
    TimeProvider clock) : IDataSeeder
{
    private const int SlotDays = 7;
    private const int FirstSlotHour = 10;
    private const int LastSlotHour = 16;

    public void Seed()
    {
        if (branchRepository.Count() > 0)
        {
            return;
        }

        branchRepository.SaveAll(
        [
            NewBranch("BR-001", "BankPilot MG Road Branch", LocationType.BRANCH, "12 MG Road, Bengaluru",
                "560001", 12.9756, 77.6050, "Mon-Sat 10:00-16:00",
                "Home Loans", "Personal Loans", "Business Loans"),
            NewBranch("BR-002", "BankPilot Koramangala Branch", LocationType.BRANCH,
                "80 Feet Road, Koramangala, Bengaluru", "560034", 12.9352, 77.6245,
                "Mon-Sat 10:00-16:00", "Vehicle Loans", "Education Loans", "Personal Loans"),
            NewBranch("BR-003", "BankPilot Indiranagar ATM", LocationType.ATM,
                "100 Feet Road, Indiranagar, Bengaluru", "560038", 12.9784, 77.6408, "24x7",
                "Cash Withdrawal", "Cash Deposit"),
            NewBranch("BR-004", "BankPilot Whitefield Partner Office", LocationType.PARTNER_OFFICE,
                "ITPL Main Road, Whitefield, Bengaluru", "560066", 12.9698, 77.7500,
                "Mon-Fri 09:30-17:30", "Loan Enquiries", "Document Collection"),
            NewBranch("BR-005", "BankPilot Fort Branch", LocationType.BRANCH, "21 Fort, Mumbai", "400001",
                18.9322, 72.8347, "Mon-Sat 10:00-16:00",
                "Home Loans", "Business Loans", "Vehicle Loans", "Education Loans"),
        ]);

        List<Officer> officers =
        [
            NewOfficer("OFF-101", "Rahul Mehta", OfficerRole.LOAN_OFFICER, "BR-001",
                "rahul.mehta@bankpilot.example.com", "+918012345678",
                ProductCategory.HOME, ProductCategory.PERSONAL),
            NewOfficer("OFF-102", "Priya Nair", OfficerRole.RELATIONSHIP_MANAGER, "BR-001",
                "priya.nair@bankpilot.example.com", "+918012345679",
                ProductCategory.PERSONAL, ProductCategory.EDUCATION),
            NewOfficer("OFF-103", "Arjun Rao", OfficerRole.LOAN_OFFICER, "BR-002",
                "arjun.rao@bankpilot.example.com", "+918012345680",
                ProductCategory.BUSINESS, ProductCategory.VEHICLE),
            NewOfficer("OFF-104", "Sneha Iyer", OfficerRole.RELATIONSHIP_MANAGER, "BR-002",
                "sneha.iyer@bankpilot.example.com", "+918012345681",
                ProductCategory.HOME, ProductCategory.BUSINESS),
            NewOfficer("OFF-105", "Vikram Shah", OfficerRole.LOAN_OFFICER, "BR-005",
                "vikram.shah@bankpilot.example.com", "+912212345678",
                ProductCategory.VEHICLE, ProductCategory.EDUCATION),
            NewOfficer("OFF-106", "Anita Desai", OfficerRole.RELATIONSHIP_MANAGER, "BR-005",
                "anita.desai@bankpilot.example.com", "+912212345679",
                ProductCategory.HOME, ProductCategory.PERSONAL, ProductCategory.BUSINESS),
        ];
        officerRepository.SaveAll(officers);
        officerSlotRepository.SaveAll(SlotsFor(officers));
    }

    private List<OfficerSlot> SlotsFor(List<Officer> officers)
    {
        var today = clock.GetUtcNow().UtcDateTime.Date;
        var slots = new List<OfficerSlot>();
        foreach (var officer in officers)
        {
            for (int day = 1; day <= SlotDays; day++)
            {
                for (int hour = FirstSlotHour; hour <= LastSlotHour; hour++)
                {
                    slots.Add(new OfficerSlot(officer.OfficerId,
                        DateTime.SpecifyKind(today.AddDays(day).AddHours(hour), DateTimeKind.Utc)));
                }
            }
        }
        return slots;
    }

    private static Branch NewBranch(string id, string name, LocationType type, string address, string pinCode,
        double latitude, double longitude, string workingHours, params string[] services) => new()
    {
        BranchId = id,
        Name = name,
        LocationType = type,
        Address = address,
        PinCode = pinCode,
        Latitude = latitude,
        Longitude = longitude,
        WorkingHours = workingHours,
        Services = [.. services],
    };

    private static Officer NewOfficer(string id, string name, OfficerRole role, string branchId, string email,
        string phone, params ProductCategory[] specializations) => new()
    {
        OfficerId = id,
        Name = name,
        Role = role,
        BranchId = branchId,
        Email = email,
        Phone = phone,
        Specializations = [.. specializations],
    };
}
