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
├── docker-compose.development.yml
├── docker-compose.production.yml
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

## Configuración por entorno

Cada instalación usa un único `docker-compose.yml` privado. Copiá las plantillas del entorno correspondiente una vez, desde la raíz del proyecto. Git ignora las copias con credenciales. El contexto de construcción de Docker también las excluye.

Completá `POSTGRES_PASSWORD` en Compose y la misma contraseña en `ConnectionStrings:Postgres` del JSON privado. Un volumen ya inicializado conserva la contraseña anterior. Configurá una clave aleatoria de al menos 32 bytes en `Jwt:Key`, distinta para cada entorno.

### Desarrollo

```bash
cp -n docker-compose.development.yml docker-compose.yml
cp -n src/GameHub.Api/appsettings.Development.example.json src/GameHub.Api/appsettings.Development.json
```

La API local y EF CLI leen automáticamente la configuración de desarrollo. Usá PostgreSQL en localhost:5432 con base GameHub y usuario postgres. Redis escucha en 127.0.0.1:6379.

```bash
docker compose up postgres redis -d
cd src/GameHub.Api
dotnet watch run
```

### Producción

```bash
cp -n docker-compose.production.yml docker-compose.yml
cp -n src/GameHub.Api/appsettings.Production.example.json src/GameHub.Api/appsettings.Production.json
```

Completá las credenciales y los orígenes del frontend en `Cors:AllowedOrigins`. Conservá los hosts internos `postgres` y `redis`. Para compilar en Release, colocá la licencia válida de ImageSharp en `sixlabors.lic` en la raíz. Compose la entrega a la compilación como secreto de BuildKit. El JSON de producción se monta en modo de solo lectura al ejecutar la API.

```bash
docker compose up
```

Solo la API publica un puerto (8080). El arranque aplica migraciones sin cargar datos de demostración. Para reconstruir la imagen tras cambios de código usá `docker compose up --build`.

## Stack

- ASP.NET Core Minimal APIs
- Entity Framework Core
- PostgreSQL
- Redis
- FluentValidation
- Serilog
- Scalar / OpenAPI
