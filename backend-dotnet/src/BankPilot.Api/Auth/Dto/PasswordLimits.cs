using System.Text;

namespace BankPilot.Auth.Dto;

internal static class PasswordLimits
{
    // BCrypt only hashes the first 72 bytes, so longer passwords are rejected rather than silently truncated.
    internal const int MaxBytes = 72;

    internal static bool WithinBcryptLimit(string? password) =>
        password is null || Encoding.UTF8.GetByteCount(password) <= MaxBytes;
}
