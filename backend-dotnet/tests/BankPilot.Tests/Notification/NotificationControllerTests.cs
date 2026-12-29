using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using BankPilot.Loan.Entity;
using BankPilot.Loan.Exceptions;
using BankPilot.Notification.Dto;
using BankPilot.Notification.Entity;
using BankPilot.Notification.Exceptions;
using BankPilot.Notification.Service;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using ProfileNotFoundException = BankPilot.Profile.Exceptions.ProfileNotFoundException;

namespace BankPilot.Tests.Notification;

public class NotificationControllerTests : IDisposable
{
    private static readonly Guid ProfileId = Guid.Parse("3fa85f64-5717-4562-b3fc-2c963f66afa6");
    private static readonly Guid NotificationId = Guid.Parse("4d6a5b7c-8e9f-4a1b-b2c3-d4e5f6a7b8c9");
    private static readonly Guid ApplicationId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");

    private readonly INotificationService _service = Substitute.For<INotificationService>();
    private readonly StubbedApiFactory _factory;
    private readonly HttpClient _client;

    public NotificationControllerTests()
    {
        _factory = new StubbedApiFactory(s => s.AddSingleton(_service));
        _client = _factory.CreateKeyedClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private static NotificationResponse Notification(bool read) =>
        new(NotificationId, ProfileId, NotificationType.DOCUMENT_REQUEST, "Document required",
            "Please upload your address proof to continue your loan application.", ApplicationId, read,
            new DateTime(2026, 12, 7, 11, 5, 0, DateTimeKind.Utc));

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    [Fact]
    public async Task ListReturnsTheContractShapeAndPassesFilters()
    {
        _service.List(ProfileId, true, NotificationType.DOCUMENT_REQUEST).Returns([Notification(false)]);

        var response = await _client.GetAsync($"/api/v1/profiles/{ProfileId}/notifications?unreadOnly=true&type=DOCUMENT_REQUEST");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var first = (await Json(response))[0];
        Assert.Equal(NotificationId.ToString(), first.GetProperty("notificationId").GetString());
        Assert.Equal(ProfileId.ToString(), first.GetProperty("profileId").GetString());
        Assert.Equal("DOCUMENT_REQUEST", first.GetProperty("type").GetString());
        Assert.Equal(ApplicationId.ToString(), first.GetProperty("applicationId").GetString());
        Assert.False(first.GetProperty("read").GetBoolean());
        Assert.Equal("2026-12-07T11:05:00Z", first.GetProperty("createdAt").GetString());
    }

    [Fact]
    public async Task ListDefaultsToAllNotifications()
    {
        _service.List(ProfileId, false, null).Returns([]);

        var response = await _client.GetAsync($"/api/v1/profiles/{ProfileId}/notifications");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, (await Json(response)).GetArrayLength());
        _service.Received().List(ProfileId, false, null);
    }

    [Fact]
    public async Task ListMapsAnUnknownProfileToNotFoundAndBadParametersToBadRequest()
    {
        _service.List(ProfileId, false, null).Returns(_ => throw new ProfileNotFoundException());

        var notFound = await _client.GetAsync($"/api/v1/profiles/{ProfileId}/notifications");
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        Assert.Equal("NOT_FOUND", (await Json(notFound)).GetProperty("code").GetString());

        var badId = await _client.GetAsync("/api/v1/profiles/not-a-uuid/notifications");
        Assert.Equal(HttpStatusCode.BadRequest, badId.StatusCode);
        Assert.Equal("profileId is invalid", (await Json(badId)).GetProperty("message").GetString());

        var badType = await _client.GetAsync($"/api/v1/profiles/{ProfileId}/notifications?type=BAD");
        Assert.Equal(HttpStatusCode.BadRequest, badType.StatusCode);
        Assert.Equal("type is invalid", (await Json(badType)).GetProperty("message").GetString());
    }

    [Fact]
    public async Task MarkReadReturnsTheUpdatedNotificationAndMapsUnknownIdsToNotFound()
    {
        _service.MarkRead(NotificationId).Returns(Notification(true));
        var unknown = Guid.NewGuid();
        _service.MarkRead(unknown).Returns(_ => throw new NotificationNotFoundException());

        var ok = await _client.PutAsync($"/api/v1/notifications/{NotificationId}/read", null);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.True((await Json(ok)).GetProperty("read").GetBoolean());

        var notFound = await _client.PutAsync($"/api/v1/notifications/{unknown}/read", null);
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        Assert.Equal("Notification not found", (await Json(notFound)).GetProperty("message").GetString());

        var bad = await _client.PutAsync("/api/v1/notifications/not-a-uuid/read", null);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task MissingKeyIsUnauthorized()
    {
        using var anonymous = _factory.CreateClient();

        var response = await anonymous.GetAsync($"/api/v1/profiles/{ProfileId}/notifications");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}

public class ApplicationStatusControllerTests : IDisposable
{
    private static readonly Guid ApplicationId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid DocumentId = Guid.Parse("1b4e28ba-2fa1-11d2-883f-0016d3cca427");

    private readonly IApplicationStatusService _statusService = Substitute.For<IApplicationStatusService>();
    private readonly IApplicationPriorityService _priorityService = Substitute.For<IApplicationPriorityService>();
    private readonly StubbedApiFactory _factory;
    private readonly HttpClient _client;

    public ApplicationStatusControllerTests()
    {
        _factory = new StubbedApiFactory(s =>
        {
            s.AddSingleton(_statusService);
            s.AddSingleton(_priorityService);
        });
        _client = _factory.CreateKeyedClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private Task<HttpResponseMessage> PutPriority(string json) =>
        _client.PutAsync($"/api/v1/loan-applications/{ApplicationId}/priority",
            new StringContent(json, Encoding.UTF8, "application/json"));

    [Fact]
    public async Task StatusReturnsTheContractShape()
    {
        _statusService.GetStatus(ApplicationId).Returns(new ApplicationStatusResponse(ApplicationId,
            ApplicationStatus.UNDER_REVIEW, ApplicationPriority.NORMAL,
            [new DocumentValidationResponse(DocumentId, DocumentType.SALARY_SLIP, ValidationStatus.NEEDS_REVIEW,
                ["Income mismatch"])],
            ["Upload ADDRESS_PROOF"], "Upload the pending document so the officer can proceed.",
            new DateTime(2026, 12, 7, 11, 0, 0, DateTimeKind.Utc)));

        var response = await _client.GetAsync($"/api/v1/loan-applications/{ApplicationId}/status");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Json(response);
        Assert.Equal(ApplicationId.ToString(), body.GetProperty("applicationId").GetString());
        Assert.Equal("UNDER_REVIEW", body.GetProperty("status").GetString());
        Assert.Equal("NORMAL", body.GetProperty("priority").GetString());
        var document = body.GetProperty("documents")[0];
        Assert.Equal(DocumentId.ToString(), document.GetProperty("documentId").GetString());
        Assert.Equal("NEEDS_REVIEW", document.GetProperty("validationStatus").GetString());
        Assert.Equal("Income mismatch", document.GetProperty("issues")[0].GetString());
        Assert.Equal("Upload ADDRESS_PROOF", body.GetProperty("pendingItems")[0].GetString());
        Assert.Equal("2026-12-07T11:00:00Z", body.GetProperty("updatedAt").GetString());
    }

    [Fact]
    public async Task StatusMapsUnknownApplicationToNotFoundAndBadIdToBadRequest()
    {
        var unknown = Guid.NewGuid();
        _statusService.GetStatus(unknown).Returns(_ => throw new ApplicationNotFoundException());

        var notFound = await _client.GetAsync($"/api/v1/loan-applications/{unknown}/status");
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        Assert.Equal("Application not found", (await Json(notFound)).GetProperty("message").GetString());

        var bad = await _client.GetAsync("/api/v1/loan-applications/not-a-uuid/status");
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task PriorityReturnsTheResultForAValidRequest()
    {
        _priorityService.SetPriority(ApplicationId, Arg.Any<SetPriorityRequest>()).Returns(
            new PriorityResultResponse(ApplicationId, ApplicationPriority.URGENT, new DateOnly(2026, 12, 15),
                ["Overdraft facility up to 50000"]));

        var response = await PutPriority("{\"priority\":\"URGENT\",\"reason\":\"Medical emergency\",\"deadline\":\"2026-12-15\"}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Json(response);
        Assert.Equal("URGENT", body.GetProperty("priority").GetString());
        Assert.Equal("2026-12-15", body.GetProperty("deadline").GetString());
        Assert.Equal("Overdraft facility up to 50000", body.GetProperty("alternativeSuggestions")[0].GetString());
    }

    [Fact]
    public async Task PriorityRejectsMissingPriorityMalformedBodiesAndServiceErrors()
    {
        var missing = await PutPriority("{\"reason\":\"x\"}");
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal("priority is mandatory", (await Json(missing)).GetProperty("message").GetString());

        var malformed = await PutPriority("{\"priority\":\"HIGH\"}");
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Equal("Malformed request body", (await Json(malformed)).GetProperty("message").GetString());

        var tooLong = await PutPriority("{\"priority\":\"URGENT\",\"reason\":\"" + new string('r', 256) + "\"}");
        Assert.Equal("reason must be at most 255 characters", (await Json(tooLong)).GetProperty("message").GetString());

        _priorityService.DidNotReceiveWithAnyArgs().SetPriority(default, default!);

        _priorityService.SetPriority(ApplicationId, Arg.Any<SetPriorityRequest>())
            .Returns(_ => throw new InvalidPriorityRequestException("deadline must be a future date"));
        var rejected = await PutPriority("{\"priority\":\"URGENT\"}");
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Equal("deadline must be a future date", (await Json(rejected)).GetProperty("message").GetString());
    }
}
