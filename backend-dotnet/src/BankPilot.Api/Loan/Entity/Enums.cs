namespace BankPilot.Loan.Entity;

public enum ApplicationPriority
{
    NORMAL,
    URGENT
}

public enum ApplicationStatus
{
    DRAFT,
    SUBMITTED,
    UNDER_REVIEW,
    APPROVED,
    REJECTED,
    DISBURSED
}

public enum DocumentType
{
    ID_PROOF,
    ADDRESS_PROOF,
    SALARY_SLIP,
    BANK_STATEMENT,
    OTHER
}

public enum LoanCategory
{
    HOME,
    PERSONAL,
    BUSINESS,
    VEHICLE,
    EDUCATION
}

public enum ValidationStatus
{
    PENDING,
    VALID,
    INVALID,
    NEEDS_REVIEW
}
