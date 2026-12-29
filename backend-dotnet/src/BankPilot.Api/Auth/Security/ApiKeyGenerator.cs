using System.Security.Cryptography;

namespace BankPilot.Auth.Security;

public class ApiKeyGenerator
{
    private const string Prefix = "bp_";
    private const int KeyBytes = 16;

    public virtual string Generate() => Prefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(KeyBytes)).ToLowerInvariant();
}
