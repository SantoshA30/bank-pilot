using System.Net;
using System.Text;
using System.Text.Json;
using BankPilot.Assistant.Dto;
using BankPilot.Assistant.Exceptions;
using BankPilot.Assistant.Service;
using NSubstitute;

namespace BankPilot.Tests.Assistant;

public class GroqChatServiceTests
{
    private const string ApiKey = "test-api-key";
    private const string Model = "openai/gpt-oss-20b";

    private readonly ITextRedactionService _redaction = Substitute.For<ITextRedactionService>();
    private readonly FakeHandler _handler = new();

    public GroqChatServiceTests()
    {
        _redaction.Redact(Arg.Any<string?>()).Returns(call => call.Arg<string?>());
    }

    private GroqChatService Service(string? apiKey = ApiKey) => new(new HttpClient(_handler), _redaction, apiKey, Model);

    private static string Completion(string? content, string model = Model) =>
        JsonSerializer.Serialize(new
        {
            model,
            choices = new[] { new { message = new { role = "assistant", content } } }
        });

    private JsonElement SentBody() => JsonDocument.Parse(_handler.LastBody!).RootElement;

    [Fact]
    public void ReturnsResponseWhenApiCallSucceeds()
    {
        _handler.Respond(HttpStatusCode.OK, Completion("  A home loan is...  "));

        var result = Service().GetChatCompletion(new ChatRequest("What is a home loan?", []));

        Assert.Equal("A home loan is...", result.Reply);
        Assert.Equal(Model, result.Model);
        Assert.Equal("Bearer " + ApiKey, _handler.LastAuthorization);
        Assert.Equal(GroqChatService.GroqApiUrl, _handler.LastUri);
        var body = SentBody();
        Assert.Equal(Model, body.GetProperty("model").GetString());
        Assert.Equal(700, body.GetProperty("max_completion_tokens").GetInt32());
        Assert.Equal(0.2, body.GetProperty("temperature").GetDouble());
    }

    [Fact]
    public void IncludesSystemPromptAndHistory()
    {
        _handler.Respond(HttpStatusCode.OK, Completion("You need..."));
        List<ChatHistoryEntry> history = [new("user", "Hi"), new("assistant", "Hello!")];

        Service().GetChatCompletion(new ChatRequest("What documents?", history));

        var messages = SentBody().GetProperty("messages");
        Assert.Equal(4, messages.GetArrayLength());
        Assert.Equal("system", messages[0].GetProperty("role").GetString());
        Assert.Contains("Loan360 AI", messages[0].GetProperty("content").GetString());
        Assert.Equal("user", messages[3].GetProperty("role").GetString());
    }

    [Fact]
    public void RedactsMessages()
    {
        _redaction.Redact("My email is test@test.com").Returns("My email is [REDACTED]");
        _handler.Respond(HttpStatusCode.OK, Completion("Response"));

        Service().GetChatCompletion(new ChatRequest("My email is test@test.com", []));

        _redaction.Received().Redact("My email is test@test.com");
        var messages = SentBody().GetProperty("messages");
        Assert.Equal("My email is [REDACTED]", messages[1].GetProperty("content").GetString());
    }

    [Fact]
    public void ThrowsWhenApiKeyIsMissing()
    {
        var ex = Assert.Throws<GroqApiException>(() => Service("").GetChatCompletion(new ChatRequest("Hello", [])));

        Assert.Contains("GROQ API key is not configured", ex.Detail);
        Assert.Equal("AI assistant is temporarily unavailable", ex.Message);
        Assert.Equal("AI_SERVICE_ERROR", ex.Code);
        Assert.Equal(HttpStatusCode.BadGateway, ex.Status);
    }

    [Fact]
    public void ThrowsWhenResponseHasNoChoices()
    {
        _handler.Respond(HttpStatusCode.OK, "{\"choices\":[],\"model\":\"" + Model + "\"}");

        var ex = Assert.Throws<GroqApiException>(() => Service().GetChatCompletion(new ChatRequest("Hello", [])));

        Assert.Contains("no assistant response", ex.Detail);
    }

    [Fact]
    public void ThrowsWhenAssistantContentIsBlank()
    {
        _handler.Respond(HttpStatusCode.OK, Completion("   "));

        var ex = Assert.Throws<GroqApiException>(() => Service().GetChatCompletion(new ChatRequest("Hello", [])));

        Assert.Contains("empty assistant response", ex.Detail);
    }

    [Fact]
    public void WrapsTransportAndHttpFailures()
    {
        _handler.Respond(HttpStatusCode.InternalServerError, "{}");
        var http = Assert.Throws<GroqApiException>(() => Service().GetChatCompletion(new ChatRequest("Hello", [])));
        Assert.Contains("Failed to call GROQ API", http.Detail);
        Assert.IsType<HttpRequestException>(http.InnerException);

        _handler.Fail(new HttpRequestException("Network error"));
        var network = Assert.Throws<GroqApiException>(() => Service().GetChatCompletion(new ChatRequest("Hello", [])));
        Assert.Contains("Failed to call GROQ API", network.Detail);
    }

    [Fact]
    public void LimitsHistoryTo12Messages()
    {
        _handler.Respond(HttpStatusCode.OK, Completion("Response"));
        var history = Enumerable.Range(1, 14)
            .Select(i => new ChatHistoryEntry(i % 2 == 1 ? "user" : "assistant", i.ToString())).ToList();

        Service().GetChatCompletion(new ChatRequest("Latest message", history));

        var messages = SentBody().GetProperty("messages");
        // system + 12 history + current
        Assert.Equal(14, messages.GetArrayLength());
        Assert.Equal("3", messages[1].GetProperty("content").GetString());
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        private Func<HttpResponseMessage> _next = () => new HttpResponseMessage(HttpStatusCode.OK);

        public string? LastBody { get; private set; }

        public string? LastAuthorization { get; private set; }

        public string? LastUri { get; private set; }

        public void Respond(HttpStatusCode status, string json) =>
            _next = () => new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

        public void Fail(Exception exception) => _next = () => throw exception;

        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastBody = request.Content!.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult();
            LastAuthorization = request.Headers.Authorization?.ToString();
            LastUri = request.RequestUri?.ToString();
            return _next();
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(Send(request, cancellationToken));
    }
}
