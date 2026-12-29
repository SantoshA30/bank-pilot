using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace BankPilot.Assistant.Dto;

/// <summary>A single chat history entry containing role and content.</summary>
public record ChatHistoryEntry(
    [Required(AllowEmptyStrings = false, ErrorMessage = "must not be blank")]
    [RegularExpression("^(user|assistant)$", ErrorMessage = "Role must be 'user' or 'assistant'")]
    string Role,
    [Required(AllowEmptyStrings = false, ErrorMessage = "must not be blank")]
    string Content);

/// <summary>Request payload for chat completion.</summary>
public record ChatRequest
{
    public ChatRequest(string message, List<ChatHistoryEntry>? history)
    {
        Message = message;
        History = history ?? [];
    }

    [Required(AllowEmptyStrings = false, ErrorMessage = "Message cannot be blank")]
    [StringLength(2000, ErrorMessage = "Message cannot exceed 2000 characters")]
    public string Message { get; init; }

    // The Java record does not cascade validation into history entries.
    [ValidateNever]
    public List<ChatHistoryEntry> History { get; init; }
}

/// <summary>Response payload for chat completion.</summary>
public record ChatResponse(string Reply, string? Model);

/// <summary>Request payload for GROQ Chat Completions API.</summary>
public record GroqChatCompletionRequest(
    [property: JsonPropertyName("model")] string Model,
    [property: JsonPropertyName("messages")] List<GroqMessage> Messages,
    [property: JsonPropertyName("max_completion_tokens")] int? MaxCompletionTokens,
    [property: JsonPropertyName("temperature")] double? Temperature);

/// <summary>Response payload from GROQ Chat Completions API.</summary>
public record GroqChatCompletionResponse(
    [property: JsonPropertyName("choices")] List<GroqChoice>? Choices,
    [property: JsonPropertyName("model")] string? Model);

public record GroqChoice([property: JsonPropertyName("message")] GroqMessage? Message);

public record GroqMessage(
    [property: JsonPropertyName("role")] string? Role,
    [property: JsonPropertyName("content")] string? Content);
