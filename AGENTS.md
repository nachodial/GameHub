# Repository Guidelines

## Session Handover

When the available context is nearly exhausted, pause at a safe point and give the user a short, copyable handover prompt before ending the session. Include the objective, decisions, problems and fixes, verification results, uncommitted changes, and the next pending step. Keep interactive questions open until the user answers.

## Project Structure & Module Organization

GameHub is a .NET 10 ASP.NET Core Minimal API project. The solution is `GameHub.slnx`; the API lives in `src/GameHub.Api/`.

- `Presentation/` contains HTTP endpoints, filters, and SignalR hubs.
- `Application/` contains DTOs, services, validators, CLI commands, and shared interfaces/models.
- `Domain/` contains entities, enums, constants, and game-specific domain models.
- `Infrastructure/` contains EF Core, migrations, Redis, JWT, SignalR, OpenAPI, CORS, and other technical integrations.

Follow the existing feature shape when adding modules, for example `Application/Matches/{DTOs,Services,Validators}` plus `Presentation/Api/Matches/MatchEndpoints.cs`.

Prefer simple solutions that follow native .NET conventions and existing project patterns. Introduce new abstractions, layers, or dependencies only when they solve a concrete problem.

## Guest & Account Flow

Every session starts as an anonymous `User`; an `Account` is optional and can be added later.

- `POST /api/auth/anonymous` creates a `User` with a random nickname and the `Guest` role, returns an access token and sets the refresh cookie.
- `POST /api/auth/register` (authenticated) attaches an `Account` to the **same** `User`, removes `Guest`, adds `Player`, and returns a new token. Profile data is preserved.
- `POST /api/auth/login` authenticates an account. `POST /api/auth/refresh` rotates the refresh cookie and `POST /api/auth/logout` revokes it.
- The JWT carries `sub`, `nickname`, `isGuest`, and one `role` claim per role. `GET /api/auth/me` returns `UserDto` (`id`, `email`, `nickname`, `avatar`, `roles`). The field `email` is non-null only for registered users.

## Matchmaking & Private Invites

- `GET /api/matches` is paginated (`{ items, page, pageSize, totalCount, totalPages }`) and supports `gameId`, `status`, `visibility`, `participantUserId`, `createdFrom`, `createdTo`, `sort`, `page`, and `pageSize` filters.
- Authenticated users can list public and private matches. A new player joining a private match by id must supply the password. Creation rejects `FriendsOnly`. Spectator admission is disabled.
- `POST /api/matches/custom` adds the creator as owner and first player. The engine validates capacity, settings and seats. Seat identifiers can be nonconsecutive. Freeze the effective settings, limits, module, catalog version and engine version on creation. Resolve the engine by `(GameModule, EngineVersion)`.
- Only the current owner sees the pending room's `JoinCode`. The invitation URL `/join?code={joinCode}` uses `POST /api/matches/join-by-code/{joinCode}` and bypasses the password. Rotate the code on ownership transfer. Invalidate it on start or cancellation. Existing members can rejoin by id.
- The owner can start from the minimum. Reaching a finite maximum starts automatically. The owner or an admin can cancel a pending room. Only an admin can explicitly cancel a running match. Leaving a pending room frees the seat. Leaving during play records abandonment and delegates the outcome to the engine.
- Use `/hubs/realtime` and `JoinMatchGroup(matchId)` for the lobby. Use `/hubs/game?matchId=…` for `SendAction(actionType, payload, expectedRevision)` and `RequestSnapshot()`. Restore subscriptions and fetch current state on reconnect. See [the client contract](docs/partidas.md).
- Presence is per participant, match and phase on a single API instance. The last relevant connection starts a grace period when it closes. After two minutes in the lobby, a player can still reconnect until cleanup removes the seat. During play the one-minute deadline is strict. These defaults also apply on initial entry into each phase and on restart. The worker checks every ten seconds by default (Disconnect:CheckInterval). Turn limits and inactivity rules are separate, future game decisions.

## Build, Test, and Development Commands

Keep the development API on the host with hot reload. Use Compose only for PostgreSQL and Redis during development. After initial configuration, the two startup commands below must work without extra scripts or manual environment exports.

- `dotnet restore GameHub.slnx` restores NuGet packages.
- `dotnet build GameHub.slnx` builds the API and catches compile-time issues.
- `docker compose up postgres redis -d` starts local PostgreSQL and Redis dependencies.
- `cd src/GameHub.Api && dotnet watch run` runs the API locally with hot reload.
- `docker compose up` builds and runs the production stack using the private production Compose file. See [deployment instructions](docs/despliegue.md).
- `dotnet ef migrations add <Name> --project src/GameHub.Api` creates a new EF migration after model changes.

## Coding Style & Naming Conventions

Use C# conventions already present in the codebase: four-space indentation, file-scoped organization by feature, `PascalCase` for public types/methods, `camelCase` for locals and parameters, and `Async` suffixes for asynchronous methods. Nullable reference types and implicit usings are enabled.

Keep dependencies flowing toward the domain. `Presentation` adapts HTTP and SignalR, `Application` coordinates use cases, `Domain` holds rules, and `Infrastructure` implements external concerns. Prefer FluentValidation for request validation and extension methods under `Infrastructure/Extensions` for service registration.

## Testing Guidelines

Use the existing `tests/GameHub.Api.Tests` project in `GameHub.slnx`. Prefer unit tests for domain/game engine rules and integration tests for endpoints, EF Core behavior, and SignalR flows. Use names like `PlacePiece_WhenColumnIsFull_ReturnsInvalidMove`.

Run `dotnet test GameHub.slnx -m:1`. Integration tests create disposable PostgreSQL databases through `TestDb`. `RealtimeTests` uses Kestrel, HTTP and WebSockets on loopback.

## Commit & Pull Request Guidelines

Recent commits are short Spanish summaries, for example `agregar soporte para cli` and `game engine`. Keep commits concise, imperative, and scoped to one change.

Pull requests should include a brief description, commands run (`dotnet build`, `dotnet test`, Docker checks), database migration notes, and screenshots or request examples when endpoint behavior changes. Link related issues when available.

## Security & Configuration Tips

- Keep shared, non-sensitive defaults in `appsettings.json`. Use ASP.NET Core's built-in loading of `appsettings.Development.json` and `appsettings.Production.json` for environment-specific API settings.
- Keep secrets out of the development template and the production example in `docs/despliegue.md`. Keep the active `docker-compose.yml` and both environment-specific JSON files out of Git and Docker images. Mount the production JSON read-only at runtime.
- Keep API connection strings in the corresponding JSON file. Limit Compose configuration to container needs. Avoid duplicate configuration sources such as an additional `.env` file.
- Local development uses PostgreSQL on `5432`, Redis on `6379`, and the API on `5045` (HTTP).
