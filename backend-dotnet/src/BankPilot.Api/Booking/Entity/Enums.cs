namespace BankPilot.Booking.Entity;

public enum BookingMode
{
    VIDEO,
    BRANCH_VISIT
}

public enum BookingStatus
{
    CONFIRMED,
    CANCELLED,
    COMPLETED
}

public enum FeedbackTargetType
{
    AI_GUIDANCE,
    CONSULTATION
}

public enum LocationType
{
    BRANCH,
    ATM,
    PARTNER_OFFICE
}

public enum OfficerRole
{
    RELATIONSHIP_MANAGER,
    LOAN_OFFICER
}

public enum ProductCategory
{
    HOME,
    PERSONAL,
    BUSINESS,
    VEHICLE,
    EDUCATION
}
