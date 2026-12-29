using System.Runtime.CompilerServices;

namespace BankPilot.Tests;

internal static class TestEnvironment
{
    // The demo user seeded from appsettings.json must not exist in test hosts.
    [ModuleInitializer]
    internal static void DisableDemoUser()
    {
        Environment.SetEnvironmentVariable("BankPilot__DemoUser__Enabled", "false");
        Environment.SetEnvironmentVariable("BankPilot__Database__Path", ":memory:");
    }
}
