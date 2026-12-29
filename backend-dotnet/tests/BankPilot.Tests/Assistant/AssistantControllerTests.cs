using System.Net;
using System.Text;
using System.Text.Json;
using BankPilot.Assistant.Dto;
using BankPilot.Assistant.Exceptions;
using BankPilot.Assistant.Service;
using BankPilot.Tests.Notification;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace BankPilot.Tests.Assistant;

public class AssistantControllerTests : IDisposable
{
    private readonly IGroqChatService _groq = Substitute.For<IGroqChatService>();
    private readonly StubbedApiFactory _factory;
    private readonly HttpClient _client;

    public AssistantControllerTests()
    {
        _factory = new StubbedApiFactory(s => s.AddSingleton(_groq));
        _client = _factory.CreateKeyedClient();
        _groq.GetChatCompletion(Arg.Any<ChatRequest>()).Returns(new ChatResponse("Hi there!", "openai/gpt-oss-20b"));
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private Task<HttpResponseMessage> Chat(string json) =>
        _client.PostAsync("/api/v1/api/v1/assistant/chat", new StringContent(json, Encoding.UTF8, "application/json"));

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    [Fact]
    public async Task ReturnsReplyWhenRequestIsValid()
    {
        _groq.GetChatCompletion(Arg.Any<ChatRequest>())
            .Returns(new ChatResponse("A home loan is a financial product...", "openai/gpt-oss-20b"));

        var response = await Chat("{\"message\":\"What is a home loan?\",\"history\":[]}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Json(response);
        Assert.Equal("A home loan is a financial product...", body.GetProperty("reply").GetString());
        Assert.Equal("openai/gpt-oss-20b", body.GetProperty("model").GetString());
    }

    [Theory]
    [InlineData("{\"message\":\"   \",\"history\":[]}", "Message cannot be blank")]
    [InlineData("{\"history\":[]}", "Message cannot be blank")]
    public async Task RejectsBlankOrMissingMessage(string json, string message)
    {
        var response = await Chat(json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await Json(response);
        Assert.Equal("BAD_REQUEST", body.GetProperty("code").GetString());
        Assert.Equal(message, body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task RejectsTooLongMessage()
    {
        var response = await Chat("{\"message\":\"" + new string('a', 2001) + "\"}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await Json(response);
        Assert.Equal("BAD_REQUEST", body.GetProperty("code").GetString());
        Assert.Equal("Message cannot exceed 2000 characters", body.GetProperty("message").GetString());
    }

    [Theory]
    [InlineData("{\"message\":\"Hello\",\"history\":[]}")]
    [InlineData("{\"message\":\"Hello\"}")]
    [InlineData("{\"message\":\"Hello\",\"history\":null}")]
    public async Task AcceptsEmptyOrMissingHistory(string json)
    {
        var response = await Chat(json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        _groq.Received().GetChatCompletion(Arg.Is<ChatRequest>(r => r.History.Count == 0));
    }

    [Fact]
    public async Task GroqFailureIsHiddenBehindAGenericBadGateway()
    {
        _groq.GetChatCompletion(Arg.Any<ChatRequest>())
            .Returns(_ => throw new GroqApiException("GROQ API key is not configured"));

        var response = await Chat("{\"message\":\"Hello\"}");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        var body = await Json(response);
        Assert.Equal("AI_SERVICE_ERROR", body.GetProperty("code").GetString());
        Assert.Equal("AI assistant is temporarily unavailable", body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task MissingKeyIsUnauthorized()
    {
        using var anonymous = _factory.CreateClient();

        var response = await anonymous.PostAsync("/api/v1/api/v1/assistant/chat",
            new StringContent("{\"message\":\"Hello\"}", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
