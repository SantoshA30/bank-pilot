using System.Text.RegularExpressions;

namespace BankPilot.Assistant.Service;

public interface ITextRedactionService
{
    /// <summary>Redacts sensitive information; null or blank input is returned unchanged.</summary>
    string? Redact(string? text);
}

public class TextRedactionService : ITextRedactionService
{
    private const string Redacted = "[REDACTED]";

    // Java \d and \s are ASCII-only; [0-9] keeps the matching identical.
    private static readonly Regex[] SensitivePatterns =
    [
        // Email addresses
        new(@"\b[A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        // PAN card format: 5 letters, 4 digits, 1 letter
        new(@"\b[A-Z]{5}[0-9]{4}[A-Z]\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        // Phone numbers with optional country code and formatting
        new(@"(?<![A-Za-z0-9])(?:\+?[0-9][0-9 ()\-]{6,}[0-9])(?![A-Za-z0-9])", RegexOptions.CultureInvariant),
        // Password/token patterns
        new(@"\b(?:password|passwd|otp|api[-_ ]?key|token|secret)[ \t\n\x0B\f\r]*[:=][ \t\n\x0B\f\r]*[^ \t\n\x0B\f\r]+",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
    ];

    public string? Redact(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return text;
        }

        var redacted = text;
        foreach (var pattern in SensitivePatterns)
        {
            redacted = pattern.Replace(redacted, Redacted);
        }

        return redacted;
    }
}
