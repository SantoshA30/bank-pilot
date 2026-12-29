using System.ComponentModel.DataAnnotations;
using BankPilot.Profile.Dto;
using BankPilot.Profile.Entity;

namespace BankPilot.Tests.Profile;

public class ProfileDtoTests
{
    private static HashSet<string> Violations(object dto)
    => BankPilot.Tests.Auth.MvcValidation.Violations(dto);

    // 64-char local part plus dotted labels of at most 63 chars so only the total length varies.
    private static string EmailOfLength(int total) =>
        new string('a', 64) + "@" + new string('b', 63) + "." + new string('b', 63) + "."
        + new string('b', total - 64 - 1 - 63 - 1 - 63 - 1 - 4) + ".com";

    private static CreateProfileRequest Profile(ProfileType? type, string? name, string? email, string? phone) =>
        new(type, name, email, phone);

    private static CreateProfileRequest ValidProfile() =>
        Profile(ProfileType.INDIVIDUAL, "Priya Sharma", "priya.sharma@example.com", "+919876543210");

    [Fact]
    public void ValidProfileRequestHasNoViolations() => Assert.Empty(Violations(ValidProfile()));

    [Fact]
    public void MissingProfileTypeIsRejected() =>
        Assert.Equal(["profileType is mandatory"], Violations(Profile(null, "n", "n@example.com", "1")));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void MissingOrBlankNameIsRejected(string? name) =>
        Assert.Equal(["name is mandatory"], Violations(Profile(ProfileType.JOINT, name, "n@example.com", "1")));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void MissingOrEmptyEmailIsRejected(string? email) =>
        Assert.Equal(["email is mandatory"], Violations(Profile(ProfileType.JOINT, "n", email, "1")));

    [Fact]
    public void WhitespaceOnlyEmailIsRejectedAsMandatoryAndInvalid() =>
        Assert.Equal(new HashSet<string> { "email is mandatory", "email is invalid" },
            Violations(Profile(ProfileType.JOINT, "n", "  ", "1")));

    [Theory]
    [InlineData("no-at-sign")]
    [InlineData("a@")]
    [InlineData("@example.com")]
    public void MalformedEmailIsRejected(string email) =>
        Assert.Equal(["email is invalid"], Violations(Profile(ProfileType.JOINT, "n", email, "1")));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void MissingOrBlankPhoneIsRejected(string? phone) =>
        Assert.Equal(["phone is mandatory"],
            Violations(Profile(ProfileType.SMALL_BUSINESS, "n", "n@example.com", phone)));

    [Fact]
    public void NameAndPhoneBoundaryIs255Characters()
    {
        Assert.Empty(Violations(Profile(ProfileType.INDIVIDUAL, new string('n', 255), "n@example.com", new string('9', 255))));
        Assert.Equal(["name must be at most 255 characters"],
            Violations(Profile(ProfileType.INDIVIDUAL, new string('n', 256), "n@example.com", "1")));
        Assert.Equal(["phone must be at most 255 characters"],
            Violations(Profile(ProfileType.INDIVIDUAL, "n", "n@example.com", new string('9', 256))));
    }

    [Fact]
    public void EmailBoundaryIs255Characters()
    {
        Assert.Equal(255, EmailOfLength(255).Length);
        Assert.Empty(Violations(Profile(ProfileType.INDIVIDUAL, "n", EmailOfLength(255), "1")));
        Assert.Contains("email must be at most 255 characters",
            Violations(Profile(ProfileType.INDIVIDUAL, "n", EmailOfLength(256), "1")));
    }

    [Fact]
    public void PhoneHasNoFormatCheck() =>
        Assert.Empty(Violations(Profile(ProfileType.INDIVIDUAL, "n", "n@example.com", "call me maybe #1")));

    [Fact]
    public void ProfileToStringsOmitEmailAndPhone()
    {
        var response = new ProfileResponse(Guid.NewGuid(), ProfileType.INDIVIDUAL, "Priya Sharma",
            "priya.sharma@example.com", "+919876543210", Tier.STANDARD, DateTime.UtcNow);

        foreach (string text in new[] { ValidProfile().ToString(), response.ToString() })
        {
            Assert.DoesNotContain("priya.sharma@example.com", text);
            Assert.DoesNotContain("+919876543210", text);
        }

        Assert.Contains("INDIVIDUAL", ValidProfile().ToString());
        Assert.Contains("STANDARD", response.ToString());
    }

    [Fact]
    public void ValidLinkRequestHasNoViolations() =>
        Assert.Empty(Violations(new LinkProductRequest(LinkedProductType.LOAN, "LN-2024-000456")));

    [Fact]
    public void MissingProductTypeIsRejected() =>
        Assert.Equal(["productType is mandatory"], Violations(new LinkProductRequest(null, "AC-1")));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void MissingOrBlankProductNumberIsRejected(string? number) =>
        Assert.Equal(["productNumber is mandatory"],
            Violations(new LinkProductRequest(LinkedProductType.ACCOUNT, number)));

    [Fact]
    public void ProductNumberBoundaryIs255CharactersAndHasNoFormatCheck()
    {
        Assert.Empty(Violations(new LinkProductRequest(LinkedProductType.CARD, new string('x', 255))));
        Assert.Equal(["productNumber must be at most 255 characters"],
            Violations(new LinkProductRequest(LinkedProductType.CARD, new string('x', 256))));
        Assert.Empty(Violations(new LinkProductRequest(LinkedProductType.CARD, "!! odd / number ??")));
    }
}
