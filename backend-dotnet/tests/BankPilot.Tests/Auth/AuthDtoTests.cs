using System.ComponentModel.DataAnnotations;
using BankPilot.Auth.Dto;
using BankPilot.Auth.Entity;

namespace BankPilot.Tests.Auth;

public class AuthDtoTests
{
    private static HashSet<string> Violations(object dto)
    => BankPilot.Tests.Auth.MvcValidation.Violations(dto);

    // 64-char local part plus dotted labels of at most 63 chars so only the total length varies.
    private static string EmailOfLength(int total) =>
        new string('a', 64) + "@" + new string('b', 63) + "." + new string('b', 63) + "."
        + new string('b', total - 64 - 1 - 63 - 1 - 63 - 1 - 4) + ".com";

    private static SignUpRequest SignUp(string? name, string? email, string? phone, string? username,
        string? password, string? employeeId) =>
        new(UserType.BANK_EMPLOYEE, name, email, phone, username, password, employeeId);

    private static SignUpRequest Valid() => SignUp("Name", "n@example.com", "+91", "username", "password1", "EMP-1");

    private static SignUpRequest WithPassword(string? password) =>
        SignUp("Name", "n@example.com", "+91", "username", password, "EMP-1");

    [Fact]
    public void ToStringNeverContainsPasswordOrApiKey()
    {
        var signUp = new SignUpRequest(UserType.CUSTOMER, "Priya", "p@example.com", "+91", "priya.sharma",
            "SuperSecret1", null);
        var login = new LoginRequest("priya.sharma", "SuperSecret1");
        var auth = new AuthResponse(Guid.NewGuid(), UserType.CUSTOMER, "priya.sharma", "bp_topsecretkey", null);

        Assert.Contains("priya.sharma", signUp.ToString());
        Assert.DoesNotContain("SuperSecret1", signUp.ToString());
        Assert.Contains("priya.sharma", login.ToString());
        Assert.DoesNotContain("SuperSecret1", login.ToString());
        Assert.Contains("priya.sharma", auth.ToString());
        Assert.DoesNotContain("bp_topsecretkey", auth.ToString());
    }

    [Fact]
    public void EmployeeIdRuleOnlyAppliesToBankEmployees()
    {
        SignUpRequest Req(UserType type, string? id) =>
            new(type, "Name", "n@example.com", "+91", "username", "password1", id);

        Assert.True(Req(UserType.CUSTOMER, null).IsEmployeeIdProvidedForEmployee);
        Assert.True(Req(UserType.BANK_EMPLOYEE, "EMP-1").IsEmployeeIdProvidedForEmployee);
        Assert.False(Req(UserType.BANK_EMPLOYEE, null).IsEmployeeIdProvidedForEmployee);
        Assert.False(Req(UserType.BANK_EMPLOYEE, "  ").IsEmployeeIdProvidedForEmployee);
    }

    [Fact]
    public void FieldsAtExactly255CharactersAreAccepted()
    {
        string max = new('x', 255);
        Assert.Equal(255, EmailOfLength(255).Length);
        Assert.Empty(Violations(SignUp(max, EmailOfLength(255), max, max, "password1", max)));
    }

    [Fact]
    public void FieldsAt256CharactersAreRejected()
    {
        string over = new('x', 256);
        Assert.Equal(["name must be at most 255 characters"],
            Violations(SignUp(over, "n@example.com", "+91", "username", "password1", "E")));
        Assert.Equal(["email must be at most 255 characters"],
            Violations(SignUp("Name", EmailOfLength(256), "+91", "username", "password1", "E")));
        Assert.Equal(["phone must be at most 255 characters"],
            Violations(SignUp("Name", "n@example.com", over, "username", "password1", "E")));
        Assert.Equal(["username must be between 4 and 255 characters"],
            Violations(SignUp("Name", "n@example.com", "+91", over, "password1", "E")));
        Assert.Equal(["employeeId must be at most 255 characters"],
            Violations(SignUp("Name", "n@example.com", "+91", "username", "password1", over)));
    }

    [Fact]
    public void PasswordAcceptsUpTo72BytesAndRejectsMore()
    {
        Assert.Empty(Violations(WithPassword(new string('a', 72))));
        Assert.Equal(["password must be at most 72 bytes"], Violations(WithPassword(new string('a', 73))));
        Assert.Empty(Violations(new LoginRequest("user", new string('a', 72))));
        Assert.Equal(["password must be at most 72 bytes"], Violations(new LoginRequest("user", new string('a', 73))));
    }

    [Fact]
    public void PasswordLimitCountsBytesNotCharacters()
    {
        Assert.Empty(Violations(WithPassword(new string('\u00e9', 36))));
        Assert.Equal(["password must be at most 72 bytes"], Violations(WithPassword(new string('\u00e9', 37))));
        Assert.Equal(["password must be at most 72 bytes"],
            Violations(new LoginRequest("user", new string('\u00e9', 37))));
    }

    [Fact]
    public void PasswordMinimumIsEightCharacters()
    {
        Assert.Equal(["password must be at least 8 characters"], Violations(WithPassword("1234567")));
        Assert.Empty(Violations(WithPassword("12345678")));
    }

    [Fact]
    public void ValidRequestHasNoViolationsAndNullPasswordIsLeftToMandatoryCheck()
    {
        Assert.Empty(Violations(Valid()));
        Assert.Equal(["password is mandatory"], Violations(WithPassword(null)));
        Assert.Equal(["password is mandatory"], Violations(new LoginRequest("user", null)));
    }
}
