using BankPilot.Assistant.Service;

namespace BankPilot.Tests.Assistant;

public class TextRedactionServiceTests
{
    private readonly TextRedactionService _service = new();

    [Theory]
    [InlineData("Contact me at user@example.com for details", "Contact me at [REDACTED] for details")]
    [InlineData("My PAN is ABCDE1234F", "My PAN is [REDACTED]")]
    [InlineData("Call me at +91 98765 43210", "Call me at [REDACTED]")]
    [InlineData("My password: secret123", "My [REDACTED]")]
    [InlineData("api_key=abc123xyz", "[REDACTED]")]
    [InlineData("What documents do I need for a home loan?", "What documents do I need for a home loan?")]
    public void RedactsSensitiveValuesOnly(string input, string expected) =>
        Assert.Equal(expected, _service.Redact(input));

    [Fact]
    public void HandlesMultipleSensitivePatterns()
    {
        string result = _service.Redact("Email: test@test.com, PAN: ABCDE1234F, Phone: 9876543210")!;

        Assert.Contains("[REDACTED]", result);
        Assert.DoesNotContain("test@test.com", result);
        Assert.DoesNotContain("ABCDE1234F", result);
        Assert.DoesNotContain("9876543210", result);
    }

    [Fact]
    public void ReturnsNullForNullAndInputUnchangedForBlank()
    {
        Assert.Null(_service.Redact(null));
        Assert.Equal("   ", _service.Redact("   "));
    }
}
