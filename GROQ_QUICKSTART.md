# GROQ AI Chatbot - Quick Start Guide

## Prerequisites

- .NET SDK compatible with the backend's `net8.0` target (verify with `dotnet --list-sdks`)
- Node.js 18+
- GROQ API Key (get from [console.groq.com](https://console.groq.com))

## 5-Minute Setup

### 1. Set Environment Variables

Use ASP.NET Core configuration variables (`__` maps to `:`). Set them in the terminal that will start the backend; do not commit or print your key.

**Windows (PowerShell):**
```powershell
$env:Groq__Api__Key = "<your-groq-api-key>"
```

**Linux/Mac:**
```bash
export Groq__Api__Key="<your-groq-api-key>"
```

### 2. Start Backend

Run from the repository root:

```powershell
Set-Location backend-dotnet
dotnet restore BankPilot.sln
dotnet run --project src\BankPilot.Api\BankPilot.Api.csproj --no-launch-profile
```

Backend listens on `http://localhost:8888`, configured in `src/BankPilot.Api/appsettings.json`, with path base `/api/v1`. The startup log should show `Now listening on: http://localhost:8888`.

`BankPilot.sln` is named explicitly because the folder also contains `BankPilot.slnx`.

### 3. Start Frontend

Open a new terminal:

From the repository root:

```powershell
Set-Location frontend
npm install  # First time only
npm start
```

✅ Frontend runs on `http://localhost:4200`

### 4. Test the Chatbot

1. Open browser: `http://localhost:4200`
2. Click **"Ask Loan360 AI"** button (bottom-right corner)
3. Try asking:
   - "What documents do I need?"
   - "Am I eligible for a loan?"
   - "How do I track my application?"

## API Testing (Optional)

The current assistant endpoint is `http://localhost:8888/api/v1/api/v1/assistant/chat`. The double prefix is intentional in this example: `Program.cs` applies `/api/v1` as the path base and `AssistantController` declares `/api/v1/assistant`. The frontend service and backend integration tests use the same path.

Use a BankPilot API key returned by `POST /api/v1/auth/signup` or `POST /api/v1/auth/login`, not the GROQ key:

```powershell
$apiKey = "<bankpilot-api-key-from-signup-or-login>"
$body = @{ message = "What is a home loan?"; history = @() } | ConvertTo-Json
Invoke-RestMethod -Method Post `
  -Uri "http://localhost:8888/api/v1/api/v1/assistant/chat" `
  -ContentType "application/json" `
  -Headers @{ "x-api-key" = $apiKey } `
  -Body $body
```

A successful response contains `reply` and `model`. A missing BankPilot API key returns 401; a GROQ failure returns 502 with code `AI_SERVICE_ERROR`.

## Troubleshooting

### "AI assistant is temporarily unavailable"

**Cause:** GROQ API key not set or invalid

**Fix:**
1. Check whether the variable is set without printing its value: `[bool]$env:Groq__Api__Key` (PowerShell) or `test -n "$Groq__Api__Key" && echo "Key is set"` (bash).
2. Set `Groq__Api__Key` correctly in the backend terminal. The service also supports `GROQ_API_KEY` as a fallback, but `Groq:Api:Key` configuration takes precedence.
3. Restart the backend application

### "Connection refused" or 404 errors

**Cause:** Backend not running or wrong URL

**Fix:**
1. Verify the backend is running: check for `Now listening on: http://localhost:8888`.
2. Check the assistant URL above and confirm `frontend/proxy.conf.json` forwards `/api/v1` to `http://localhost:8888`. Other backend endpoints normally use a single `/api/v1` prefix.

### Frontend build errors

**Fix:**
Run from `frontend/`:

```powershell
node --version
npm --version
npm install
npm run build
```

Read the actual installation/build error and resolve it; do not delete the lockfile or weaken compiler checks.

## Configuration Options

### Change AI Model

```powershell
$env:Groq__Model = "<model-id-available-in-your-groq-account>"
```

Restart the backend after changing the model. The configured default is `openai/gpt-oss-20b`; check your GROQ console for currently available model IDs. `Groq:Model` configuration takes precedence over the legacy `GROQ_MODEL` fallback, so use `Groq__Model` to override the value in `appsettings.json`.

## Project Structure

```
bank-pilot/
├── backend-dotnet/
│   ├── BankPilot.sln
│   ├── BankPilot.slnx
│   ├── src/BankPilot.Api/
│   │   ├── BankPilot.Api.csproj    # .NET 8 / ASP.NET Core
│   │   ├── Program.cs             # Host, DI, middleware and routes
│   │   ├── appsettings.json       # GROQ configuration and port 8888
│   │   └── Assistant/
│   │       ├── AssistantServiceCollectionExtensions.cs
│   │       ├── Controller/        # AssistantController.cs
│   │       ├── Service/           # GroqChatService.cs, TextRedactionService.cs
│   │       ├── Dto/               # AssistantDtos.cs
│   │       └── Exceptions/        # GroqApiException.cs
│   └── tests/BankPilot.Tests/
│       ├── BankPilot.Tests.csproj # xUnit, NSubstitute, MVC Testing, Coverlet
│       └── Assistant/            # Controller, GROQ and redaction tests
├── frontend/
│   └── src/app/
│       ├── core/assistant/         # 🆕 API service
│       └── shared/assistant/       # 🆕 Updated UI component
└── docs/
    ├── groq-integration-setup.md   # Detailed setup
    └── groq-integration-summary.md # Implementation summary
```

## Documentation

- **[Detailed Setup Guide](docs/groq-integration-setup.md)** - Full configuration options
- **[Implementation Summary](docs/groq-integration-summary.md)** - Architecture and design

The linked guides describe the .NET integration. Follow `.claude/rules/dotnet-conventions.md` and `.claude/rules/testing-standards.md` when changing the backend.

## Support

For issues or questions:
1. Check troubleshooting section above
2. Review detailed docs in `docs/` folder
3. Check application logs in backend console

## Next Steps

After basic setup works:
1. From `backend-dotnet/`, run the focused assistant tests:
   `dotnet test BankPilot.sln --filter "FullyQualifiedName~BankPilot.Tests.Assistant"`.
2. Run `dotnet build BankPilot.sln --configuration Release --no-restore`, then
   `dotnet test BankPilot.sln --configuration Release --no-build --collect:"XPlat Code Coverage" --results-directory TestResults`.
3. Read the current `TestResults/**/coverage.cobertura.xml` and verify overall production line and branch coverage are each at least 80%; collecting coverage does not enforce this gate automatically.
4. Follow `.claude/skills/implementation-quality/SKILL.md` before delivery, and configure production secrets, monitoring and logging separately.

---

**Happy coding!** 🚀
