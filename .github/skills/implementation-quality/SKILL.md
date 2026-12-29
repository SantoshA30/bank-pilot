---
name: implementation-quality
description: "Use when: implementing a Jira feature, adding positive and negative test journeys, selecting the repository test tooling, and verifying at least 80 percent coverage."
argument-hint: "Jira requirements and acceptance criteria"
---

# Implementation Quality

Deliver the Jira acceptance criteria as maintainable production code with focused automated tests for successful and failing behavior.

## Procedure

1. Inspect the repository's language, package manager, application structure, linting, testing framework, and existing test conventions before editing. The .NET 8 / C# backend lives under `backend-dotnet/`: `BankPilot.sln` contains the ASP.NET Core project `src/BankPilot.Api/` and xUnit project `tests/BankPilot.Tests/`. Backend work and commands belong there, not in the legacy `backend/` tree. Angular work and commands belong in `frontend/`.
2. Convert each acceptance criterion into observable positive and negative scenarios. Include validation failures, authorization or boundary failures when applicable, error handling, and edge cases.
3. Implement the smallest coherent production change that satisfies the requirement. Preserve existing public APIs and project conventions.
4. Add or update automated tests using the repository's established test framework. For the backend, use `tests/BankPilot.Tests/`, xUnit, NSubstitute and `Microsoft.AspNetCore.Mvc.Testing`; for Angular, place Jasmine specs beside the relevant implementation.
5. Run the narrow affected tests first, then the project test suite with coverage enabled. For the backend, from `backend-dotnet/` run `dotnet restore BankPilot.sln`, `dotnet build BankPilot.sln --configuration Release --no-restore`, then `dotnet test BankPilot.sln --configuration Release --no-build --collect:"XPlat Code Coverage" --results-directory TestResults`. Explicitly target the `.sln` because a `.slnx` also exists. For Angular, use `npm run build` and `npx ng test --watch=false --browsers=ChromeHeadless --code-coverage` from `frontend/`.
6. Capture measured coverage from the current run. The changed feature must be covered by tests. For the backend, verify overall production line and branch coverage are each at least 80% using the generated `TestResults/**/coverage.cobertura.xml` (`line-rate` and `branch-rate` multiplied by 100); collecting coverage does not enforce this threshold automatically. For Angular, overall statement and line coverage must each be at least 80%. Report changed production files' coverage as well; missing reports or metrics fail the gate.
7. Run the applicable lint, typecheck, build, or formatter checks. Report exact commands and results.

## Completion Contract

Do not claim completion until all of these are true:

- Positive and negative journeys have automated tests.
- The relevant test suite passes.
- Coverage is measured and is at least 80% for each required metric (backend: line and branch; frontend: statement and line).
- Static checks required by the repository pass.
- The final response identifies changed files, test evidence, coverage, and residual risks.

## Guardrails

- Do not fabricate coverage. If coverage cannot run, diagnose the repository setup and stop before pull-request creation.
- Do not lower coverage thresholds, skip tests, or weaken assertions solely to satisfy the threshold.
- Do not change unrelated code to inflate coverage.