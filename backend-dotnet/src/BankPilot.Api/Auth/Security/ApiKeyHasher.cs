using System.Security.Cryptography;
using System.Text;

namespace BankPilot.Auth.Security;

public class ApiKeyHasher
{
    public virtual string Hash(string apiKey) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(apiKey))).ToLowerInvariant();
}
