# GROQ AI Integration Setup

This document explains how to configure and use the GROQ AI-powered chatbot in BankPilot.

## Overview

The Loan360 AI assistant now uses GROQ's Chat Completions API to provide intelligent responses to user queries. The integration includes:

- **Backend**: .NET 8 / C# / ASP.NET Core endpoint (`/api/v1/api/v1/assistant/chat`) that communicates with GROQ
- **Frontend**: Angular component with real-time AI chat capabilities
- **Security**: Text redaction service that reduces sensitive data sent to GROQ; it is not a guarantee of confidentiality

## Prerequisites

1. GROQ API key (obtain from [GROQ Console](https://console.groq.com))
2. .NET SDK compatible with the backend's `net8.0` target (check `dotnet --list-sdks`)
3. Node.js 18+ (for frontend)

## Configuration

### Backend Setup

1. **Set the GROQ API Key**

   Set `Groq__Api__Key` in the terminal that will start the backend. ASP.NET Core maps `__` to `:`; the variable overrides `Groq:Api:Key` in `appsettings.json`. Do not commit or print keys.

   **Windows (PowerShell):**
   ```powershell
   $env:Groq__Api__Key = "<your-groq-api-key>"
   ```

   **Windows (CMD):**
   ```cmd
   set "Groq__Api__Key=<your-groq-api-key>"
   ```

   **Linux/Mac:**
   ```bash
   export Groq__Api__Key="<your-groq-api-key>"
   ```

2. **Optional: Configure the Model**

   The default model is `openai/gpt-oss-20b`. To use a different model:

   ```powershell
   $env:Groq__Model = "<model-id-available-in-your-groq-account>"
   ```

   Check your GROQ console for currently available model IDs. The service supports `GROQ_API_KEY` and `GROQ_MODEL` as fallbacks, but `Groq:Api:Key` and `Groq:Model` configuration take precedence. Use `Groq__Model` to override the configured default and restart the backend.

3. **Build and Run**

   From the repository root:

   ```powershell
   Set-Location backend-dotnet
   dotnet restore BankPilot.sln
   dotnet build BankPilot.sln --configuration Release --no-restore
   dotnet run --project src\BankPilot.Api\BankPilot.Api.csproj --no-launch-profile
   ```

   The backend listens at `http://localhost:8888`, as configured in `src/BankPilot.Api/appsettings.json`, with path base `/api/v1`. Explicitly target `BankPilot.sln` because a `.slnx` also exists.

### Frontend Setup

1. **Install Dependencies**

   From the `frontend/` directory:

   ```bash
   npm install
   ```

2. **Run Development Server**

   ```bash
   npm start
   ```

   The application will be available at `http://localhost:4200`

   `frontend/proxy.conf.json` forwards `/api/v1` to `http://localhost:8888`.

## API Endpoint

### POST /api/v1/api/v1/assistant/chat

The current full URL is `http://localhost:8888/api/v1/api/v1/assistant/chat`: `Program.cs` applies `/api/v1` as the path base and `AssistantController` declares `/api/v1/assistant`. The frontend service and backend tests use this double prefix; other endpoints normally use a single `/api/v1`.

Send a BankPilot `x-api-key` returned by signup or login. This is distinct from the GROQ key configured on the server.

**Request:**
```json
{
  "message": "What documents do I need for a home loan?",
  "history": [
    {
      "role": "user",
      "content": "Hi"
    },
    {
      "role": "assistant",
      "content": "Hello! How can I help you today?"
    }
  ]
}
```

**Response:**
```json
{
  "reply": "For a home loan, you typically need: 1. Identity proof (PAN card, Aadhaar), 2. Address proof, 3. Last 6 months salary slips, 4. Last 1 year bank statements, 5. Property documents. The exact requirements may vary.",
  "model": "openai/gpt-oss-20b"
}
```

**Error Response (502):**
```json
{
  "code": "AI_SERVICE_ERROR",
  "message": "AI assistant is temporarily unavailable"
}
```

## Features

### Text Redaction

The backend automatically redacts sensitive information before sending to GROQ:
- Email addresses
- PAN card numbers
- Phone numbers
- Passwords/API keys/tokens

### Request Bounds and Timeout

- Maximum message length: 2000 characters
- Maximum history: 12 messages
- Maximum completion tokens: 700
- Named GROQ `HttpClient` timeout: 25 seconds

These bounds do not implement request-rate limiting. No automatic retry policy is registered.

### System Prompt

The AI is configured with specific guardrails:
- Focuses on loan guidance and financial literacy
- Never asks for sensitive information
- Doesn't invent product details or make guarantees
- Redirects urgent financial distress cases to bank support

## UI Features

The chatbot interface includes:
- Floating assistant button in bottom-right corner
- Chat panel with message history
- Quick question suggestions
- Loading indicator with animated typing dots
- Error handling with fallback messages
- Mobile-responsive design

## Testing

### Manual Testing

1. Open the application at `http://localhost:4200`
2. Click "Ask Loan360 AI" button in bottom-right
3. Try asking:
   - "What documents do I need?"
   - "Am I eligible for a loan?"
   - "How do I track my application?"

### API Testing with PowerShell

```powershell
$apiKey = "<bankpilot-api-key-from-signup-or-login>"
$body = @{ message = "What is the loan application process?"; history = @() } | ConvertTo-Json
Invoke-RestMethod -Method Post `
  -Uri "http://localhost:8888/api/v1/api/v1/assistant/chat" `
  -ContentType "application/json" `
  -Headers @{ "x-api-key" = $apiKey } `
  -Body $body
```

Missing authentication returns 401; invalid message input returns 400.

### Automated Tests and Coverage

From `backend-dotnet/`, run:

```powershell
dotnet test BankPilot.sln --filter "FullyQualifiedName~BankPilot.Tests.Assistant"
dotnet build BankPilot.sln --configuration Release --no-restore
dotnet test BankPilot.sln --configuration Release --no-build --collect:"XPlat Code Coverage" --results-directory TestResults
```

The suite uses xUnit, NSubstitute and `Microsoft.AspNetCore.Mvc.Testing`. Read the Cobertura report attached to the current run under `TestResults/**/coverage.cobertura.xml` and verify overall production line and branch coverage are each at least 80% (`line-rate` and `branch-rate` multiplied by 100). Coverlet collection alone does not enforce this gate; missing evidence is not a pass.

## Troubleshooting

### "AI assistant is temporarily unavailable"

**Cause:** GROQ API key is missing or invalid

**Solution:**
1. Check `[bool]$env:Groq__Api__Key` in the backend terminal without printing the key
2. Check the API key is valid at GROQ Console
3. Restart the backend application after setting the key

### Missing GROQ Configuration

**Cause:** Environment variable not set

**Solution:** Set `Groq__Api__Key` before starting the application. The API returns a generic `AI_SERVICE_ERROR` message; it does not expose configuration details to clients.

### Connection timeout

**Cause:** Network issues or GROQ API is down

**Solution:**
1. Check internet connectivity
2. Verify GROQ API status
3. Check firewall settings

## Architecture

```
┌─────────────┐         ┌──────────────┐         ┌─────────────┐
│   Angular   │         │ ASP.NET Core │         │   GROQ API  │
│  Component  │────────▶│  Controller  │────────▶│             │
│             │  HTTP   │              │  HTTPS  │             │
└─────────────┘         └──────────────┘         └─────────────┘
                              │
                              ▼
                        ┌──────────────┐
                        │   Redaction  │
                        │   Service    │
                        └──────────────┘
```

## Security Considerations

1. **Never commit API keys** to version control
2. **Use environment variables** for all credentials
3. **Text redaction** happens before external API calls
4. **Rate limiting** must be configured separately before production; payload bounds alone do not prevent abuse
5. **Error messages** don't leak internal details
6. **HTTPS required** in production

## Production Deployment

For production:

1. Use secrets management (Azure Key Vault, AWS Secrets Manager, etc.)
2. Enable HTTPS/TLS
3. Set up monitoring and alerting
4. Configure rate limiting at API gateway level
5. Use production-grade models
6. Implement request logging (without sensitive data)

## References

- [GROQ API Documentation](https://console.groq.com/docs)
- [Backend API Contracts](./api/)
- [Implementation Summary](./groq-integration-summary.md)
- [Quick Start Guide](../GROQ_QUICKSTART.md)
