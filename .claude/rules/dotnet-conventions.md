---
paths:
  - "backend-dotnet/src/**/*.cs"
  - "backend-dotnet/**/*.csproj"
---

# .NET 8 / C# Conventions (ASP.NET Core backend)

Use the existing `backend-dotnet/BankPilot.sln` solution, with production code in `backend-dotnet/src/BankPilot.Api/` and tests in `backend-dotnet/tests/BankPilot.Tests/`. Do not implement features in the legacy backend tree.

## Feature layout

Each capability (e.g. `Profile`, `Auth`, `Booking`, `Loan`, `Notification`, `Assistant`) keeps its existing folders and `BankPilot.<Feature>` namespaces. Mirror the relevant feature's conventions when adding a capability:

- `Controller/` - thin `[ApiController]` classes derived from `ControllerBase`; no business logic or direct repository access.
- `Service/` - interfaces such as `IProfileService` and implementations such as `ProfileServiceImpl`; controllers depend on the interface.
- `Repository/` - repository interfaces and EF Core implementations using the shared `Data/BankPilotDbContext.cs`.
- `Entity/` - persistence entities and `IEntityTypeConfiguration<T>` mappings; never expose entities as API response types.
- `Dto/` - request/response records or classes, distinct from entities; the service layer maps between entities and DTOs.
- Feature `Exceptions/` - typed business exceptions derived from the shared `ApiException`, handled by `Exceptions/GlobalExceptionHandler.cs`.
- `<Feature>ServiceCollectionExtensions.cs` - registers feature services with the appropriate DI lifetimes, called from `Program.cs`.
- Shared `Common/`, `Config/` and `Data/` - events, OpenAPI configuration and database context. Do not introduce coverage exclusions just to meet the threshold.

## Style

- Use constructor or primary-constructor injection, following existing code; avoid service-location in controllers and services.
- Keep `net8.0`, nullable reference types and implicit usings enabled. Use PascalCase for types and public members, camelCase for parameters and local variables, and existing namespace conventions.
- Validate inbound DTOs with DataAnnotations (`[Required]`, `[StringLength]`, `[Range]`) and `IValidatableObject` or existing validators for cross-field rules. Retain existing custom validation attributes where the API contract requires them.
- Validation messages are short and explicit: `"<field> is mandatory"`, `"<field> must <constraint>"`. Model-state errors use `GlobalExceptionHandler.InvalidModelState`.
- Use `[Route]`, HTTP-method attributes and existing `[Tags]` conventions. Declare response status/type metadata with `[ProducesResponseType]` where needed so Swashbuckle reflects success and failure contracts. OpenAPI is served at `/api/v1/v3/api-docs/v1`, with UI at `/api/v1/swagger-ui/index.html`; preserve the configured paths.
- Preserve JSON camelCase fields, string enum values and `docs/api/` contracts. Do not rename externally visible enum values to match internal style.
- Use `async`/`await` for asynchronous I/O and pass cancellation tokens where supported; do not block on tasks with `.Result` or `.Wait()`.

## Error handling

- Business and unexpected errors funnel through the registered `IExceptionHandler` (`GlobalExceptionHandler`) into the `ApiError` shape defined in `docs/api/`: `code` and `message`. Do not add ad hoc controller/service catches to shape errors, or substitute a different error envelope.
- Never leak stack traces or internal exception messages to clients; log unexpected exceptions through `ILogger<T>.LogError` before returning the generic 500 response. Do not log credentials or customer data.

## Persistence

- Follow the existing EF Core / SQLite mappings, key types (including `Guid`) and ID-generation rules. Do not change existing keys, table names or persisted enum representations without a requirement.
- Preserve repository and transaction boundaries. Use the established feature interfaces and shared events for cross-feature collaboration; this is one API project, not independently deployable services.
