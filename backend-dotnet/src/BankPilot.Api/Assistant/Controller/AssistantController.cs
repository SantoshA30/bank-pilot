using BankPilot.Assistant.Dto;
using BankPilot.Assistant.Service;
using Microsoft.AspNetCore.Mvc;

namespace BankPilot.Assistant.Controller;

/// <summary>REST controller for AI assistant chat interactions.</summary>
[ApiController]
[Route("/api/v1/assistant")]
public class AssistantController(IGroqChatService groqChatService) : ControllerBase
{
    [HttpPost("chat")]
    public ActionResult<ChatResponse> Chat([FromBody] ChatRequest request) =>
        Ok(groqChatService.GetChatCompletion(request));
}
