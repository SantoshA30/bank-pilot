using BankPilot.Assistant.Service;

namespace BankPilot.Assistant;

public static class AssistantServiceCollectionExtensions
{
    public const string HttpClientName = "groq";

    public static IServiceCollection AddAssistantModule(this IServiceCollection services, IConfiguration configuration)
    {
        // Java used connect 10s / read 25s; a 25s total timeout is the closest single-value equivalent.
        services.AddHttpClient(HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(25));
        services.AddSingleton<ITextRedactionService, TextRedactionService>();
        services.AddScoped<IGroqChatService>(sp =>
        {
            var config = sp.GetRequiredService<IConfiguration>();
            string? apiKey = FirstNonEmpty(config["Groq:Api:Key"], Environment.GetEnvironmentVariable("GROQ_API_KEY"));
            string model = FirstNonEmpty(config["Groq:Model"], Environment.GetEnvironmentVariable("GROQ_MODEL"))
                ?? "openai/gpt-oss-20b";
            return new GroqChatService(sp.GetRequiredService<IHttpClientFactory>().CreateClient(HttpClientName),
                sp.GetRequiredService<ITextRedactionService>(), apiKey, model);
        });
        return services;
    }

    private static string? FirstNonEmpty(params string?[] values) => values.FirstOrDefault(v => !string.IsNullOrEmpty(v));
}
