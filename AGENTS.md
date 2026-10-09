# Repository Guidelines

## Project Structure & Module Organization

GameHub is a .NET 10 ASP.NET Core Minimal API project. The solution is `GameHub.slnx`; the API lives in `src/GameHub.Api/`.

- `Api/` contains endpoint groups, filters, and HTTP-facing adapters.
- `Application/` contains DTOs, services, validators, CLI commands, and shared interfaces/models.
- `Domain/` contains entities, enums, constants, and game-specific domain models.
- `Infrastructure/` contains EF Core, migrations, Redis, JWT, SignalR, OpenAPI, CORS, and other technical integrations.

Follow the existing feature shape when adding modules, for example `Application/Matches/{DTOs,Services,Validators}` plus `Api/Matches/MatchEndpoints.cs`.

## Build, Test, and Development Commands

- `dotnet restore GameHub.slnx` restores NuGet packages.
- `dotnet build GameHub.slnx` builds the API and catches compile-time issues.
- `docker compose up postgres redis -d` starts local PostgreSQL and Redis dependencies.
- `cd src/GameHub.Api && dotnet watch run` runs the API locally with hot reload.
- `docker compose up --build api` builds and runs the full containerized stack.
- `dotnet ef migrations add <Name> --project src/GameHub.Api` creates a new EF migration after model changes.

## Coding Style & Naming Conventions

Use C# conventions already present in the codebase: four-space indentation, file-scoped organization by feature, `PascalCase` for public types/methods, `camelCase` for locals and parameters, and `Async` suffixes for asynchronous methods. Nullable reference types and implicit usings are enabled.

Keep dependencies flowing toward the domain: `Api` adapts HTTP, `Application` coordinates use cases, `Domain` holds rules, and `Infrastructure` implements external concerns. Prefer FluentValidation for request validation and extension methods under `Infrastructure/Extensions` for service registration.

## Testing Guidelines

There is currently no test project. For new tests, add a project such as `tests/GameHub.Api.Tests` and include it in `GameHub.slnx`. Prefer unit tests for domain/game engine rules and integration tests for endpoints, EF Core behavior, and SignalR flows. Use names like `PlacePiece_WhenColumnIsFull_ReturnsInvalidMove`.

Run tests with `dotnet test GameHub.slnx` once a test project exists.

## Commit & Pull Request Guidelines

Recent commits are short Spanish summaries, for example `agregar soporte para cli` and `game engine`. Keep commits concise, imperative, and scoped to one change.

Pull requests should include a brief description, commands run (`dotnet build`, `dotnet test`, Docker checks), database migration notes, and screenshots or request examples when endpoint behavior changes. Link related issues when available.

## Security & Configuration Tips

Do not commit real secrets. Use `appsettings.Development.json`, environment variables, or Docker Compose overrides for local values. Default local services use PostgreSQL on `5432`, Redis on `6379`, and the API container on `8080`.
