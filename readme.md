# Proyecto base para ASP.NET Core

## Filosofía

Este proyecto toma algunas ideas de Clean Architecture (separación por capas y dependencias dirigidas hacia el dominio), pero evita patrones más pesados como CQRS o MediatR por defecto.

El objetivo es ofrecer una base mantenible para proyectos pequeños y medianos sin sobreingeniería.

## División entre capas

La dirección ideal de dependencias es:

```text
Api → Application → Domain
                ↑
        Infrastructure
```

- **Api** expone endpoints y adapta HTTP
- **Application** contiene casos de uso, DTOs y validaciones
- **Domain** contiene reglas y entidades del negocio
- **Infrastructure** contiene detalles técnicos (EF, Redis, JWT, etc.)

## Estructura

```
GameHub/
├── GameHub.slnx
├── docker-compose.yml
├── src/
│   └── GameHub.Api/
│       ├── Api/
│       │   ├── Auth/
│       │   │   ├── AuthEndpoints.cs
│       │   │   └── AuthHandlers.cs             ├─> Opcional. En caso de que los endpoints sean muy complejos, se pueden separar en handlers
│       │   └── Filters/
│       │       └── ValidationFilter.cs         ├─> Filtro para manejar errores de validación de requests de manera centralizada
│       │
│       ├── Application/
│       │   ├── Auth/
│       │   │   ├── DTOs/
│       │   │   ├── Services/
│       │   │   └── Validators/
│       │   ├── Common/
│       │   │   ├── Behaviors/    ├─> Lógica transversal a distintos casos de uso, log tiempo de requests, devolver desde caché si existe, etc (usar Middleware/Endpoint Filters)
│       │   │   ├── Interfaces/                 ├─> contratos que implementa Infrastructure (cache, email, storage, etc)
│       │   │   │   └── ICacheService.cs
│       │   │   ├── Mappings/                   ├─> Mappers para mapear entre entidades y DTOs, incluye ejemplo manual
│       │   │   │   └── CourseMappings.cs
│       │   │   └── Models/                     ├─> clases genéricas que se pueden usar en cualquier parte de la app
│       │   │       └── PagedResult.cs
│       │   └── DependencyInjection.cs          ├─> Extensión de app para inyectar dependencias de la capa de aplicación
│       │
│       ├── Domain/
│       │   ├── Constants/
│       │   │   └── Roles.cs
│       │   └── Entities/
│       │       └── Account.cs
│       │
│       ├── Infrastructure/
│       │   ├── Caching/
│       │   │   └── RedisCacheService.cs
│       │   ├── Configuration/                  ├─> Clases para trabajar con appsettings.json de forma tipada
│       │   │   └── JwtOptions.cs
│       │   ├── Data/
│       │   │   ├── Migrations/
│       │   │   ├── Seed/
│       │   │   │   └── DatabaseSeeder.cs
│       │   │   └── AppDbContext.cs
│       │   ├── Extensions/                     ├─> Extensiones para la capa de infraestructura, por ejemplo BD, autenticación, CORS, etc
│       │   │   └── MigrationsExtensions.cs
│       │   └── Transformers/
│       │       └── BearerSecuritySchemeTransformer.cs
│       │
│       ├── GameHub.Api.csproj
│       ├── Program.cs
│       ├── Dockerfile
│       ├── appsettings.json
│       └── appsettings.Development.json

```

## Agregar nuevas features

Cada feature debería seguir la misma estructura base:
Por ejemplo, para una feature de "Courses", la estructura sería:

```text
Application/
 └── Courses/
     ├── DTOs/
     │   └── CreateCourseRequest.cs
     ├── Services/
     │   └── CourseService.cs
     └── Validators/
         └── CreateCourseValidator.cs

Api/
 └── Courses/
     ├── CoursesEndpoints.cs
     └── CoursesHandlers.cs (opcional)
```

## Levantar para desarrollo

Solo levantar postgres y redis en Docker

```bash
docker compose up postgres redis -d
```

correr la api localmente con hot reload

```bash
cd src/MyApp.Api
dotnet watch run
```

## Stack

- ASP.NET Core Minimal APIs
- Entity Framework Core
- PostgreSQL
- Redis
- FluentValidation
- Serilog
- Scalar / OpenAPI
