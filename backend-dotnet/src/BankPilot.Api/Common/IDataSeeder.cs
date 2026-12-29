namespace BankPilot.Common;

/// <summary>Startup data seeding (replaces Spring CommandLineRunner/ApplicationRunner seeders); run after EnsureCreated, in registration order.</summary>
public interface IDataSeeder
{
    void Seed();
}
