using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace BankPilot.Auth.Dto;

public record LoginRequest(
    [Required(ErrorMessage = "username is mandatory")] string? Username,
    [Required(ErrorMessage = "password is mandatory")] string? Password) : IValidatableObject
{
    [JsonIgnore]
    public bool IsPasswordWithinBcryptLimit => PasswordLimits.WithinBcryptLimit(Password);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!IsPasswordWithinBcryptLimit)
        {
            yield return new ValidationResult("password must be at most 72 bytes", [nameof(Password)]);
        }
    }

    public override string ToString() => $"LoginRequest[username={Username}]";
}
