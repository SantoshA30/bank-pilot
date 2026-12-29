using BankPilot.Auth.Entity;
using BankPilot.Auth.Security;
using BankPilot.Common;
using BankPilot.Data;
using BankPilot.Profile.Service;

namespace BankPilot.Auth;

/// <summary>
/// Local-demo convenience: the database is in-memory, so keys are lost on every restart. When
/// BankPilot:DemoUser:ApiKey is set, a CUSTOMER user owning that key is created at startup.
/// </summary>
public class DemoUserSeeder(
    BankPilotDbContext db,
    IProfileService profileService,
    IPasswordEncoder passwordEncoder,
    ApiKeyHasher hasher,
    IConfiguration configuration) : IDataSeeder
{
    public void Seed()
    {
        string? apiKey = configuration["BankPilot:DemoUser:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey) || configuration["BankPilot:DemoUser:Enabled"] == "false")
        {
            return;
        }

        string username = configuration["BankPilot:DemoUser:Username"] ?? "demo";
        if (db.Set<User>().Any(u => u.Username == username))
        {
            return;
        }

        string password = configuration["BankPilot:DemoUser:Password"] ?? "demo12345";
        db.Set<User>().Add(new User
        {
            UserType = UserType.CUSTOMER,
            Name = "TEST User",
            Email = "Test@bankpilot.local",
            Phone = "1234567890",
            Username = username,
            PasswordHash = passwordEncoder.Encode(password),
            ProfileId = profileService.CreateCustomerProfile("TEST User", "demo@bankpilot.local", "1234567890"),
            ApiKeyHash = hasher.Hash(apiKey),
        });
        db.SaveChanges();
    }
}
