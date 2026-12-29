using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using BankPilot.Notification.Service;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace BankPilot.Tests.Notification;

/// <summary>One journey over all four notification and status endpoints, including the progression job.</summary>
public class NotificationApiIntegrationTests : IDisposable
{
    private const string Password = "Integ@Pass-9876";

    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private string? _apiKey;
    private string _profileId = "";

    public NotificationApiIntegrationTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) =>
            c.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["BankPilot:StatusProgression:StepDelaySeconds"] = "0",
                // The test drives the job by hand, so the background poll must not interfere.
                ["BankPilot:StatusProgression:PollIntervalMs"] = "3600000"
            })));
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private async Task<(HttpStatusCode Status, JsonElement Body)> Call(HttpMethod method, string path,
        object? body = null, bool withKey = true)
    {
        using var request = new HttpRequestMessage(method, "/api/v1" + path);
        if (withKey && _apiKey is not null)
        {
            request.Headers.Add("x-api-key", _apiKey);
        }

        if (body is string raw)
        {
            request.Content = new StringContent(raw, Encoding.UTF8, "application/json");
        }
        else if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        using var response = await _client.SendAsync(request);
        string text = await response.Content.ReadAsStringAsync();
        return (response.StatusCode, text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone());
    }

    private async Task<HttpStatusCode> Upload(string applicationId, string documentType, string fileName)
    {
        using var content = new MultipartFormDataContent
        {
            { new StringContent(documentType), "documentType" },
            { new ByteArrayContent(Encoding.UTF8.GetBytes("content")), "file", fileName }
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/loan-applications/{applicationId}/documents")
        {
            Content = content
        };
        request.Headers.Add("x-api-key", _apiKey);
        using var response = await _client.SendAsync(request);
        return response.StatusCode;
    }

    private static List<string> Texts(JsonElement array) => array.EnumerateArray().Select(e => e.GetString()!).ToList();

    private static void AssertError((HttpStatusCode Status, JsonElement Body) response, HttpStatusCode status,
        string code, string message)
    {
        Assert.Equal(status, response.Status);
        Assert.Equal(code, response.Body.GetProperty("code").GetString());
        Assert.Equal(message, response.Body.GetProperty("message").GetString());
    }

    private async Task<List<JsonElement>> Notifications(string query)
    {
        var response = await Call(HttpMethod.Get, $"/profiles/{_profileId}/notifications{query}");
        Assert.Equal(HttpStatusCode.OK, response.Status);
        return response.Body.EnumerateArray().ToList();
    }

    [Fact]
    public async Task NotificationsStatusAndPriorityJourneyFromDraftToDisbursed()
    {
        var progressionJob = _factory.Services.GetServices<IHostedService>().OfType<StatusProgressionJob>().Single();

        var signUp = new
        {
            userType = "CUSTOMER",
            name = "Notification Customer",
            email = $"notif-{Guid.NewGuid()}@example.com",
            phone = "+910000000002",
            username = $"notif-{Guid.NewGuid()}",
            password = Password
        };
        var registered = await Call(HttpMethod.Post, "/auth/signup", signUp, withKey: false);
        Assert.Equal(HttpStatusCode.Created, registered.Status);
        _apiKey = registered.Body.GetProperty("apiKey").GetString();
        _profileId = registered.Body.GetProperty("profileId").GetString()!;

        var created = await Call(HttpMethod.Post, "/loan-applications", new
        {
            profileId = _profileId,
            productId = "PL-001",
            requestedAmount = 100000,
            tenureMonths = 24,
            purpose = "Medical"
        });
        string applicationId = created.Body.GetProperty("applicationId").GetString()!;
        string statusPath = $"/loan-applications/{applicationId}/status";
        string priorityPath = $"/loan-applications/{applicationId}/priority";

        // DRAFT status: nothing uploaded yet
        var draft = (await Call(HttpMethod.Get, statusPath)).Body;
        Assert.Equal(applicationId, draft.GetProperty("applicationId").GetString());
        Assert.Equal("DRAFT", draft.GetProperty("status").GetString());
        Assert.Equal("NORMAL", draft.GetProperty("priority").GetString());
        Assert.Equal(0, draft.GetProperty("documents").GetArrayLength());
        Assert.Equal(["Upload ID_PROOF", "Upload ADDRESS_PROOF", "Upload SALARY_SLIP", "Upload BANK_STATEMENT"],
            Texts(draft.GetProperty("pendingItems")));
        Assert.Equal("Upload the pending document so the officer can proceed.", draft.GetProperty("nextStep").GetString());
        Assert.False(string.IsNullOrWhiteSpace(draft.GetProperty("updatedAt").GetString()));

        // a mismatching salary slip needs review and asks for the three missing documents
        Assert.Equal(HttpStatusCode.Created, await Upload(applicationId, "SALARY_SLIP", "salary-mismatch.pdf"));
        var review = (await Call(HttpMethod.Get, statusPath)).Body;
        Assert.Equal(1, review.GetProperty("documents").GetArrayLength());
        var slip = review.GetProperty("documents")[0];
        Assert.Equal("SALARY_SLIP", slip.GetProperty("documentType").GetString());
        Assert.Equal("NEEDS_REVIEW", slip.GetProperty("validationStatus").GetString());
        Assert.Equal(["Income on payslip (85000) does not match bank statement credits (62000)."],
            Texts(slip.GetProperty("issues")));
        Assert.Equal(["Upload ID_PROOF", "Upload ADDRESS_PROOF", "Upload BANK_STATEMENT"],
            Texts(review.GetProperty("pendingItems")));

        Assert.Equal(HttpStatusCode.Created, await Upload(applicationId, "ID_PROOF", "id.pdf"));
        var requests = await Notifications("?type=DOCUMENT_REQUEST");
        Assert.Equal(3, requests.Count);
        foreach (var request in requests)
        {
            Assert.Equal(applicationId, request.GetProperty("applicationId").GetString());
            Assert.False(request.GetProperty("read").GetBoolean());
        }

        // remaining uploads and submit
        Assert.Equal(HttpStatusCode.Created, await Upload(applicationId, "ADDRESS_PROOF", "address.pdf"));
        Assert.Equal(HttpStatusCode.Created, await Upload(applicationId, "BANK_STATEMENT", "bank.pdf"));
        Assert.Equal(3, (await Notifications("?type=DOCUMENT_REQUEST")).Count);
        var submit = await Call(HttpMethod.Post, $"/loan-applications/{applicationId}/submit");
        Assert.Equal("SUBMITTED", submit.Body.GetProperty("status").GetString());
        var submitted = (await Call(HttpMethod.Get, statusPath)).Body;
        Assert.Equal("SUBMITTED", submitted.GetProperty("status").GetString());
        Assert.Equal(0, submitted.GetProperty("pendingItems").GetArrayLength());
        Assert.Single(await Notifications("?type=STATUS_UPDATE"));

        // priority: bad deadline, urgent, repeat, normal
        string past = DateOnly.FromDateTime(DateTime.Now.AddDays(-1)).ToString("yyyy-MM-dd");
        string future = DateOnly.FromDateTime(DateTime.Now.AddDays(5)).ToString("yyyy-MM-dd");
        AssertError(await Call(HttpMethod.Put, priorityPath,
                new { priority = "URGENT", reason = "Medical emergency", deadline = past }),
            HttpStatusCode.BadRequest, "BAD_REQUEST", "deadline must be a future date");

        var urgent = new { priority = "URGENT", reason = "Medical emergency", deadline = future };
        var flagged = (await Call(HttpMethod.Put, priorityPath, urgent)).Body;
        Assert.Equal("URGENT", flagged.GetProperty("priority").GetString());
        Assert.Equal(future, flagged.GetProperty("deadline").GetString());
        Assert.Equal(["Pre-approved top-up of 100000 on your existing loan", "Overdraft facility up to 50000"],
            Texts(flagged.GetProperty("alternativeSuggestions")));
        Assert.Equal("URGENT", (await Call(HttpMethod.Get, statusPath)).Body.GetProperty("priority").GetString());
        Assert.Equal(HttpStatusCode.OK, (await Call(HttpMethod.Put, priorityPath, urgent)).Status);
        Assert.Single(await Notifications("?type=URGENT_ALERT"));

        var normal = (await Call(HttpMethod.Put, priorityPath, new { priority = "NORMAL" })).Body;
        Assert.Equal("NORMAL", normal.GetProperty("priority").GetString());
        Assert.Equal(0, normal.GetProperty("alternativeSuggestions").GetArrayLength());

        AssertError(await Call(HttpMethod.Put, priorityPath, new { reason = "x" }),
            HttpStatusCode.BadRequest, "BAD_REQUEST", "priority is mandatory");
        AssertError(await Call(HttpMethod.Put, priorityPath, "{\"priority\": \"HIGH\"}"),
            HttpStatusCode.BadRequest, "BAD_REQUEST", "Malformed request body");
        string unknown = Guid.NewGuid().ToString();
        AssertError(await Call(HttpMethod.Get, $"/loan-applications/{unknown}/status"),
            HttpStatusCode.NotFound, "NOT_FOUND", "Application not found");
        AssertError(await Call(HttpMethod.Put, $"/loan-applications/{unknown}/priority", new { priority = "URGENT" }),
            HttpStatusCode.NotFound, "NOT_FOUND", "Application not found");

        // job-driven progression to DISBURSED
        progressionJob.AdvanceDueApplications();
        Assert.Equal("UNDER_REVIEW", (await Call(HttpMethod.Get, statusPath)).Body.GetProperty("status").GetString());
        progressionJob.AdvanceDueApplications();
        progressionJob.AdvanceDueApplications();
        Assert.Equal("DISBURSED", (await Call(HttpMethod.Get, statusPath)).Body.GetProperty("status").GetString());
        progressionJob.AdvanceDueApplications();
        Assert.Equal("DISBURSED", (await Call(HttpMethod.Get, statusPath)).Body.GetProperty("status").GetString());

        var linked = (await Call(HttpMethod.Get, $"/profiles/{_profileId}/linked-products")).Body;
        Assert.Equal(1, linked.GetArrayLength());
        Assert.Equal("LOAN", linked[0].GetProperty("productType").GetString());
        Assert.Equal(applicationId, linked[0].GetProperty("applicationId").GetString());

        // notifications: 4 status updates, newest first, filters, mark read
        var statusUpdates = await Notifications("?type=STATUS_UPDATE");
        Assert.Equal(4, statusUpdates.Count);
        Assert.Equal("Your application status is now DISBURSED.", statusUpdates[0].GetProperty("message").GetString());
        Assert.Equal("Your application status is now SUBMITTED.", statusUpdates[3].GetProperty("message").GetString());
        var all = await Notifications("");
        Assert.Equal(8, all.Count);
        Assert.Equal("STATUS_UPDATE", all[0].GetProperty("type").GetString());
        Assert.Equal(_profileId, all[0].GetProperty("profileId").GetString());
        string firstId = all[0].GetProperty("notificationId").GetString()!;
        for (int i = 0; i < 2; i++)
        {
            var read = await Call(HttpMethod.Put, $"/notifications/{firstId}/read");
            Assert.Equal(HttpStatusCode.OK, read.Status);
            Assert.True(read.Body.GetProperty("read").GetBoolean());
        }

        Assert.Equal(7, (await Notifications("?unreadOnly=true")).Count);
        Assert.Equal(3, (await Notifications("?unreadOnly=true&type=STATUS_UPDATE")).Count);

        // errors and security
        AssertError(await Call(HttpMethod.Put, $"/notifications/{unknown}/read"),
            HttpStatusCode.NotFound, "NOT_FOUND", "Notification not found");
        AssertError(await Call(HttpMethod.Get, $"/profiles/{unknown}/notifications"),
            HttpStatusCode.NotFound, "NOT_FOUND", "Profile not found");
        Assert.Equal(HttpStatusCode.BadRequest,
            (await Call(HttpMethod.Get, $"/profiles/{_profileId}/notifications?type=BAD")).Status);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Call(HttpMethod.Get, $"/profiles/{_profileId}/notifications", withKey: false)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Call(HttpMethod.Get, statusPath, withKey: false)).Status);
    }
}
