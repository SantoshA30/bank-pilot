using BankPilot.Auth.Dto;
using BankPilot.Auth.Entity;
using BankPilot.Auth.Exceptions;
using BankPilot.Auth.Service;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using BankPilot.Data;

namespace BankPilot.Tests.Notification;

/// <summary>Spins up the real pipeline (routing, validation, error handler, key middleware) with chosen services replaced.</summary>
internal sealed class StubbedApiFactory(Action<IServiceCollection> configureServices) : WebApplicationFactory<Program>
{
    public const string ValidKey = "bp_valid";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IHostedService>();
            var auth = Substitute.For<IAuthService>();
            auth.ResolveApiKey(Arg.Any<string?>()).Returns(call =>
                call.Arg<string?>() == ValidKey
                    ? new UserResponse(Guid.NewGuid(), UserType.CUSTOMER, "priya.sharma", "Priya Sharma",
                        "priya.sharma@example.com", "+919876543210", null, Guid.NewGuid())
                    : throw new UnauthorizedException());
            services.RemoveAll<IAuthService>();
            services.AddSingleton(auth);
            configureServices(services);
        });
    }

    public HttpClient CreateKeyedClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("x-api-key", ValidKey);
        return client;
    }
}

internal static class TestDb
{
    /// <summary>Real SQLite in-memory context, for code that needs a database transaction.</summary>
    public static BankPilotDbContext Create()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        var db = new BankPilotDbContext(new DbContextOptionsBuilder<BankPilotDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        return db;
    }
}
