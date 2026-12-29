namespace BankPilot.Auth.Security;

public interface IPasswordEncoder
{
    string Encode(string rawPassword);

    bool Matches(string rawPassword, string encodedPassword);
}

public class BCryptPasswordEncoder : IPasswordEncoder
{
    private const int WorkFactor = 10;

    public string Encode(string rawPassword) => BCrypt.Net.BCrypt.HashPassword(rawPassword, WorkFactor);

    public bool Matches(string rawPassword, string encodedPassword)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(rawPassword, encodedPassword);
        }
        catch (Exception ex) when (ex is BCrypt.Net.SaltParseException or ArgumentException)
        {
            return false;
        }
    }
}
