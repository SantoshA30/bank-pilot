---
paths:
  - "backend-dotnet/tests/**/*.cs"
  - "backend-dotnet/tests/**/*.csproj"
---

# Testing Standards (.NET backend)

- Minimum 80% overall production line AND branch coverage. From `backend-dotnet/`, run `dotnet restore BankPilot.sln`, `dotnet build BankPilot.sln --configuration Release --no-restore`, then `dotnet test BankPilot.sln --configuration Release --no-build --collect:"XPlat Code Coverage" --results-directory TestResults`. Explicitly target `BankPilot.sln` because a `.slnx` also exists.
- Coverage uses `coverlet.collector`. Read the Cobertura report attached to the current run under `TestResults/**/coverage.cobertura.xml`; multiply `line-rate` and `branch-rate` by 100 and verify both are at least 80%. Collection does not enforce a threshold automatically. Missing reports or metrics fail the gate; never claim coverage from passing tests alone.
- Use the test layer that matches what's under test, mirroring the existing suite:
  - xUnit controller tests with existing MVC validation helpers - controller and DTO validation behavior.
  - EF Core repository tests with an isolated SQLite database - persistence and mapping behavior; do not replace relational semantics with a non-relational fake.
  - xUnit `[Fact]` / `[Theory]` tests with NSubstitute - service-layer logic and dependencies.
  - `Microsoft.AspNetCore.Mvc.Testing` / `WebApplicationFactory<Program>` integration tests - a happy path plus a representative error path through the real API host, middleware and isolated test database. Reuse existing API factories and test-environment setup.
- Every new endpoint needs at minimum: a happy-path test, a missing-mandatory-field test, boundary tests (a valid edge such as a quantity of 0 where 0 is allowed, and an invalid edge such as 0 where a positive value is required), and a malformed-JSON-body test — mirror the existing controller and `GlobalExceptionHandler` tests.
- Tests live under `backend-dotnet/tests/BankPilot.Tests/<Feature>/`, following the existing `BankPilot.Tests.<Feature>` namespaces and class naming (usually `<ClassUnderTest>Tests`, e.g. `ProfileServiceImplTests`).
- Run narrow affected tests first with `dotnet test BankPilot.sln --filter "<affected tests>"`, then the full solution commands above. Report per-file coverage for changed production files. If multiple coverage reports are produced, aggregate covered/valid counts across distinct production assemblies without double-counting; do not average percentages.
- Never weaken assertions, delete tests, or change unrelated production code solely to hit the 80% threshold — fix the real gap instead.
