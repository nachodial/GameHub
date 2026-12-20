# Repository Guidelines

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

- `POST /api/auth/anonymous` creates a `User` with a random nickname and the `Guest` role, and issues a refresh token.
- `POST /api/auth/register` (authenticated) attaches an `Account` to the **same** `User`, removes `Guest`, adds `Player`, and returns a new token. Profile data is preserved.
- `POST /api/auth/login` authenticates an account; `POST /api/auth/refresh` rotates the refresh cookie; `POST /api/auth/logout` revokes it.
- The JWT carries `sub`, `nickname`, `isGuest`, and `roles`. `GET /api/auth/me` returns `UserDto` (`id`, `email`, `nickname`, `avatar`, `roles`); `email` is non-null only for registered users.

## Matchmaking & Private Invites

- `GET /api/matches` is paginated (`{ items, page, pageSize, totalCount, totalPages }`) and supports `gameId`, `status`, `visibility`, `participantUserId`, `createdFrom`, `createdTo`, `sort`, `page`, and `pageSize` filters.
- `Pending` matches are the ones waiting for players. Private matches are listed publicly; joining by id requires the password. `FriendsOnly` is not enforced until friendships exist.
- `POST /api/matches/custom` creates a pending custom match. The backend always generates a unique `JoinCode`. A private match requires a password. The creator is added as the first player with the selected seat.
- The invitation link is `/join?code={joinCode}`. It calls `POST /api/matches/join-by-code/{joinCode}`. The code is a bearer invitation and bypasses the private-match password, so never expose it to non-participants. `JoinByCode` is idempotent for users who already participate.
- `ParticipantResponse` includes `nickname` and `avatar` for lobby display. Guests can create and join matches; they only risk losing the account if the session is lost.
- Waiting-room realtime events use `RealtimeHub` groups (`match:{matchId}`): `MatchUpdated`, `MatchStarted`, and `MatchCanceled`. The client must join the group with `JoinMatchGroup(matchId)` and re-fetch on reconnect.

## Build, Test, and Development Commands

Keep the development API on the host with hot reload. Use Compose only for PostgreSQL and Redis during development. After initial configuration, the two startup commands below must work without extra scripts or manual environment exports.

- `dotnet restore GameHub.slnx` restores NuGet packages.
- `dotnet build GameHub.slnx` builds the API and catches compile-time issues.
- `docker compose up postgres redis -d` starts local PostgreSQL and Redis dependencies.
- `cd src/GameHub.Api && dotnet watch run` runs the API locally with hot reload.
- `docker compose up` builds and runs the production stack using the private production Compose file. See readme.md for setup.
- `dotnet ef migrations add <Name> --project src/GameHub.Api` creates a new EF migration after model changes.

## Coding Style & Naming Conventions

Use C# conventions already present in the codebase: four-space indentation, file-scoped organization by feature, `PascalCase` for public types/methods, `camelCase` for locals and parameters, and `Async` suffixes for asynchronous methods. Nullable reference types and implicit usings are enabled.

Keep dependencies flowing toward the domain. `Presentation` adapts HTTP and SignalR, `Application` coordinates use cases, `Domain` holds rules, and `Infrastructure` implements external concerns. Prefer FluentValidation for request validation and extension methods under `Infrastructure/Extensions` for service registration.

## Testing Guidelines

There is currently no test project. For new tests, add a project such as `tests/GameHub.Api.Tests` and include it in `GameHub.slnx`. Prefer unit tests for domain/game engine rules and integration tests for endpoints, EF Core behavior, and SignalR flows. Use names like `PlacePiece_WhenColumnIsFull_ReturnsInvalidMove`.

Run tests with `dotnet test GameHub.slnx` once a test project exists.

## Commit & Pull Request Guidelines

Recent commits are short Spanish summaries, for example `agregar soporte para cli` and `game engine`. Keep commits concise, imperative, and scoped to one change.

Pull requests should include a brief description, commands run (`dotnet build`, `dotnet test`, Docker checks), database migration notes, and screenshots or request examples when endpoint behavior changes. Link related issues when available.

## Security & Configuration Tips

- Keep shared, non-sensitive defaults in `appsettings.json`. Use ASP.NET Core's built-in loading of `appsettings.Development.json` and `appsettings.Production.json` for environment-specific API settings.
- Version templates with empty secret fields. Keep the active `docker-compose.yml` and both environment-specific JSON files out of Git and Docker images. Mount the production JSON read-only at runtime.
- Keep API connection strings in the corresponding JSON file. Limit Compose configuration to container needs. Avoid duplicate configuration sources such as an additional `.env` file.
- Local development uses PostgreSQL on `5432`, Redis on `6379`, and the API on `5045` (HTTP).
