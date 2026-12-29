using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace BankPilot.Tests.Loan;

public class LoanApiIntegrationTest(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory = factory;

    private async Task<(HttpClient Client, Guid ProfileId)> SignedInClient()
    {
        var client = _factory.CreateClient();
        var name = "u" + Guid.NewGuid().ToString("N")[..10];
        var signup = await client.PostAsJsonAsync("/api/v1/auth/signup", new
        {
            userType = "CUSTOMER", name = "Loan User", email = name + "@example.com", phone = "9999999999",
            username = name, password = "password123"
        });
        Assert.Equal(HttpStatusCode.Created, signup.StatusCode);
        using var doc = JsonDocument.Parse(await signup.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Add("x-api-key", doc.RootElement.GetProperty("apiKey").GetString());
        return (client, doc.RootElement.GetProperty("profileId").GetGuid());
    }

    private static MultipartFormDataContent Upload(string type, string fileName, string content)
    {
        var form = new MultipartFormDataContent();
        form.Add(new StringContent(type), "documentType");
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(content)), "file", fileName);
        return form;
    }

    [Fact]
    public async Task ProductsAreSeededAndFilterable()
    {
        var (client, _) = await SignedInClient();

        var all = await client.GetFromJsonAsync<JsonElement>("/api/v1/loan-products");
        Assert.Equal(5, all.GetArrayLength());
        var home = await client.GetFromJsonAsync<JsonElement>("/api/v1/loan-products?category=HOME");
        Assert.Equal("HL-001", home[0].GetProperty("productId").GetString());

        var bad = await client.GetAsync("/api/v1/loan-products?category=home");
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Contains("category is invalid", await bad.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task RequiresApiKey()
    {
        var response = await _factory.CreateClient().GetAsync("/api/v1/loan-products");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreateUploadSubmitFlow()
    {
        var (client, profileId) = await SignedInClient();

        var created = await client.PostAsJsonAsync("/api/v1/loan-applications", new
        {
            profileId, productId = "VL-001", requestedAmount = "150000.5", tenureMonths = 24, purpose = "Car"
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var app = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement;
        var id = app.GetProperty("applicationId").GetGuid();
        Assert.Equal("DRAFT", app.GetProperty("status").GetString());

        var early = await client.PostAsync($"/api/v1/loan-applications/{id}/submit", null);
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.Contains("Missing documents - ID_PROOF, ADDRESS_PROOF, SALARY_SLIP", await early.Content.ReadAsStringAsync());

        foreach (var type in new[] { "ID_PROOF", "ADDRESS_PROOF", "SALARY_SLIP" })
        {
            var up = await client.PostAsync($"/api/v1/loan-applications/{id}/documents", Upload(type, "doc.pdf", "data"));
            Assert.Equal(HttpStatusCode.Created, up.StatusCode);
        }

        var submitted = await client.PostAsync($"/api/v1/loan-applications/{id}/submit", null);
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        Assert.Contains("SUBMITTED", await submitted.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ValidationAndLookupErrors()
    {
        var (client, profileId) = await SignedInClient();

        var badId = await client.PostAsync("/api/v1/loan-applications/not-a-uuid/submit", null);
        Assert.Equal(HttpStatusCode.BadRequest, badId.StatusCode);
        Assert.Contains("applicationId is invalid", await badId.Content.ReadAsStringAsync());

        var missing = await client.PostAsync($"/api/v1/loan-applications/{Guid.NewGuid()}/submit", null);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        var invalid = await client.PostAsJsonAsync("/api/v1/loan-applications",
            new { profileId, productId = "PL-001", requestedAmount = 0, tenureMonths = 12 });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Contains("requestedAmount must be positive", await invalid.Content.ReadAsStringAsync());

        var analyzed = await client.PostAsJsonAsync("/api/v1/loan-needs/analyze",
            new { profileId, description = "I want a car", monthlyIncome = 100000, requestedAmount = 500000 });
        Assert.Equal(HttpStatusCode.OK, analyzed.StatusCode);
        Assert.Contains("VEHICLE", await analyzed.Content.ReadAsStringAsync());
    }
}
