using System.Text.Json;
using System.Text.Json.Serialization;
using BankPilot.Assistant;
using BankPilot.Auth;
using BankPilot.Booking;
using BankPilot.Common;
using BankPilot.Config;
using BankPilot.Data;
using BankPilot.Exceptions;
using BankPilot.Loan;
using BankPilot.Notification;
using BankPilot.Profile;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 12 * 1024 * 1024);
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = 10 * 1024 * 1024);

builder.Services.AddControllers(o => o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true)
    .AddJsonOptions(o =>
    {
        // Enum members keep the Java UPPER_CASE names, so they serialize/bind identically in JSON, query and route values.
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        o.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    })
    .ConfigureApiBehaviorOptions(o =>
    {
        o.InvalidModelStateResponseFactory = GlobalExceptionHandler.InvalidModelState;
    });

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// File-backed SQLite so data survives restarts; ":memory:" (used by tests) gives a throwaway database.
var dbPath = builder.Configuration["BankPilot:Database:Path"] ?? "bankpilot.db";
var dataSource = dbPath == ":memory:" ? dbPath : Path.GetFullPath(dbPath, builder.Environment.ContentRootPath);
var connection = new SqliteConnection($"DataSource={dataSource}");
connection.Open();
builder.Services.AddSingleton(connection);
builder.Services.AddDbContext<BankPilotDbContext>((sp, o) => o.UseSqlite(sp.GetRequiredService<SqliteConnection>()));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IEventPublisher, EventPublisher>();
builder.Services.AddOpenApiDocs();

builder.Services.AddProfileModule(builder.Configuration);
builder.Services.AddAuthModule(builder.Configuration);
builder.Services.AddBookingModule(builder.Configuration);
builder.Services.AddLoanModule(builder.Configuration);
builder.Services.AddNotificationModule(builder.Configuration);
builder.Services.AddAssistantModule(builder.Configuration);

var app = builder.Build();

app.UsePathBase("/api/v1");
app.UseRouting();
app.UseExceptionHandler();
app.UseOpenApiDocs();
app.UseApiKeyAuth();
app.MapControllers();

using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<BankPilotDbContext>().Database.EnsureCreated();
    foreach (var seeder in scope.ServiceProvider.GetServices<IDataSeeder>())
    {
        seeder.Seed();
    }
}

app.Run();

public partial class Program;
