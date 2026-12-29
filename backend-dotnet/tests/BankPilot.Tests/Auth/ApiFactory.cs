using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace BankPilot.Tests.Auth;

/// <summary>Boots the real app (hosted under /api/v1) with optional service overrides.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly Action<IServiceCollection>? configure;

    public ApiFactory() { }

    internal ApiFactory(Action<IServiceCollection>? configure) => this.configure = configure;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        if (configure is not null)
        {
            builder.ConfigureTestServices(configure);
        }
    }

    public HttpClient CreateApiClient() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    public async Task<ApiResult> SendAsync(HttpMethod method, string path, object? body = null, string? apiKey = null,
        HttpClient? client = null)
    {
        client ??= CreateApiClient();
        using var request = new HttpRequestMessage(method, "/api/v1" + path);
        if (body is not null)
        {
            string json = body as string ?? JsonSerializer.Serialize(body);
            request.Content = new StringContent(json, Encoding.UTF8, new MediaTypeHeaderValue("application/json"));
        }

        if (apiKey is not null)
        {
            request.Headers.Add("x-api-key", apiKey);
        }

        using var response = await client.SendAsync(request);
        string text = await response.Content.ReadAsStringAsync();
        JsonNode? json2 = null;
        if (text.Length > 0 && response.Content.Headers.ContentType?.MediaType?.Contains("json") == true)
        {
            json2 = JsonNode.Parse(text);
        }

        return new ApiResult((int)response.StatusCode, text, json2);
    }
}

public sealed record ApiResult(int Status, string Text, JsonNode? Json)
{
    public string Str(string name) => Json![name]!.GetValue<string>();

    public string Message => Str("message");

    public string Code => Str("code");
}
