using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BankPilot.Auth.Entity;
using BankPilot.Profile.Dto;

namespace BankPilot.Auth.Dto;

public record SignUpRequest(
    [Required(ErrorMessage = "userType is mandatory")] UserType? UserType,
    [Required(ErrorMessage = "name is mandatory")]
    [StringLength(255, ErrorMessage = "name must be at most 255 characters")] string? Name,
    [Required(ErrorMessage = "email is mandatory")]
    [JavaEmail(ErrorMessage = "email must be a valid email address")]
    [StringLength(255, ErrorMessage = "email must be at most 255 characters")] string? Email,
    [Required(ErrorMessage = "phone is mandatory")]
    [StringLength(255, ErrorMessage = "phone must be at most 255 characters")] string? Phone,
    // Usernames are stored and matched verbatim: case-sensitive and not trimmed.
    [Required(ErrorMessage = "username is mandatory")]
    [StringLength(255, MinimumLength = 4, ErrorMessage = "username must be between 4 and 255 characters")] string? Username,
    [Required(ErrorMessage = "password is mandatory")]
    [MinLength(8, ErrorMessage = "password must be at least 8 characters")] string? Password,
    [StringLength(255, ErrorMessage = "employeeId must be at most 255 characters")] string? EmployeeId) : IValidatableObject
{
    [JsonIgnore]
    public bool IsEmployeeIdProvidedForEmployee =>
        UserType != Entity.UserType.BANK_EMPLOYEE || !string.IsNullOrWhiteSpace(EmployeeId);

    [JsonIgnore]
    public bool IsPasswordWithinBcryptLimit => PasswordLimits.WithinBcryptLimit(Password);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!IsEmployeeIdProvidedForEmployee)
        {
            yield return new ValidationResult("employeeId is required for BANK_EMPLOYEE", [nameof(EmployeeId)]);
        }

        if (!IsPasswordWithinBcryptLimit)
        {
            yield return new ValidationResult("password must be at most 72 bytes", [nameof(Password)]);
        }
    }

    public override string ToString() => $"SignUpRequest[userType={UserType}, username={Username}]";
}
