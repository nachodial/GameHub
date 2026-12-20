# GameHub

## Partidas · Etapa 1

El [refinamiento](REFINAMIENTO.md) describe las reglas de la entrega. La API acepta invitados y usuarios registrados. Los ejemplos usan los valores numéricos de los enums de ASP.NET Core.

| Operación | Contrato |
|---|---|
| `POST /api/matches/custom` | Crea una sala con el solicitante como dueño. Devuelve 201. `visibility` admite pública (0) o privada (1), con contraseña obligatoria para la privada. |
| `POST /api/matches/{id}/join` | Con `type: 0` ingresa como jugador. Si se omite `seat`, toma el menor libre. En una privada se exige `password` para un nuevo ingreso. |
| `POST /api/matches/join-by-code/{joinCode}` | Mismo cuerpo. El código sustituye la contraseña. El enlace del cliente sigue siendo `/join?code={joinCode}`. |
| `POST /api/matches/{id}/start` | Sin cuerpo. Solo el dueño desde el mínimo. También sirve para reintentar si falla el motor. |
| `POST /api/matches/{id}/cancel` | Sin cuerpo. Dueño o admin en espera y solo admin en curso. Cierra sin ganador. |
| `DELETE /api/matches/{id}/leave` | Aplica el estado al procesar la solicitud. En espera libera la plaza. Si el inicio se confirmó primero, registra el abandono. En 4 en línea gana el rival. |

Ejemplo de creación privada con el asiento 2 y posterior ingreso por invitación desde otra sesión

```http
POST /api/matches/custom
Authorization: Bearer {{tokenA}}
Content-Type: application/json

{"gameId":1,"visibility":1,"password":"ejemplo-local","seat":2}

###
POST /api/matches/join-by-code/{{joinCode}}
Authorization: Bearer {{tokenB}}
Content-Type: application/json

{"type":0}
```

En 4 en línea, el segundo jugador completa el cupo e inicia con revisión 1. El asiento 1 mueve primero. Una desconexión conserva la plaza.

Si falla la inicialización, la sala queda en `Pending` y el ingreso sigue confirmado. Solo la respuesta HTTP del intento fallido incluye `"startErrorCode": "core.initialization_failed"`. Tras confirmar la transacción, el grupo de la sala recibe `MatchUpdated` y `MatchStartFailed` con el siguiente contenido para el segundo evento.

```json
{"matchId":42,"code":"core.initialization_failed"}
```

El cliente puede mostrar el aviso al recibirlo. Las consultas, los reingresos y la reconexión no recuperan errores anteriores. El dueño puede reintentar con `POST /api/matches/{id}/start`.

Cada jugador que abandona conserva su asiento histórico y recibe una fecha UTC en `participants[].abandonedAt`. Repetir la salida o volver a consultar por id conserva esa fecha. Las acciones posteriores se rechazan con `core.player_abandoned` si la partida sigue activa.

Cada motor implementa `IInternalGame.HandleAbandonmentAsync`. Recibe al participante ya marcado y puede ajustar sus turnos. Si devuelve `null`, el juego continúa con una nueva revisión. Si devuelve un `MatchResult`, la partida finaliza con ese resultado. El servidor guarda el cambio de participación y el estado del juego en la misma transacción.

### Cambios en el dominio

`Match` es la raíz del agregado. Usá `Match.CreateCustom` para crear una sala y `AddPlayer`, `RemoveParticipant`, `RecordAbandonment`, `MarkStarted`, `ApplyGameChange` y `CancelMatch` para modificarla. Las vistas de participantes y configuraciones reflejan los cambios de la partida y solo permiten lectura. EF Core materializa ambas listas mediante sus campos privados.

Al crear la sala, el primer guardado genera el id del participante. `LinkInitialOwner` vincula ese id al dueño dentro de la misma transacción. Para modificar una partida existente, cargá el juego y los participantes bajo el bloqueo de sala. El motor comprueba los límites y los asientos específicos del juego. La aplicación confirma la transacción antes de notificar.

### Cambios para clientes

- Se retiraron la creación administrativa con `POST /api/matches`, el reemplazo, edición y borrado de partidas y las escrituras de `/api/participants` y `/api/match-configurations`. Las consultas mantienen sus permisos. Se excluyen espectadores y `FriendsOnly` en esta etapa.
- Se eliminó `joinCode` de los cuerpos de creación e ingreso. Solo el dueño actual lo recibe en la respuesta mientras la sala espera. Si sale, hereda el jugador más antiguo y se rota el código. Sin jugadores, la sala se cancela. Al iniciar, el enlace caduca para todos. Guardá el id de partida para volver a consultar el detalle. Repetir el ingreso por id como miembro conserva el asiento.
- `ownerId` identifica al participante. `creatorUserId` identifica al usuario creador. El campo global `abandonedByUserId` se reemplazó por `abandonedAt` en cada participante. El listado y el detalle incluyen `endReason` y `winnerSeats`. Solo los jugadores reciben `revision`. El tablero se obtiene mediante el hub de juego.
- Los errores de negocio devuelven `{ "code": "..." }`. Los códigos HTTP son 400 para ajustes o juego inválidos, 403 para acceso o contraseña, 404 para partida o enlace inexistente y 409 para estado, cupo o asiento incompatibles. La validación de campos usa `ValidationProblem`.
- En `/hubs/realtime`, suscribirse con `JoinMatchGroup(matchId)` y consultar el detalle ante `MatchUpdated`, `MatchStarted` o `MatchCanceled`. Conectar a `/hubs/game?matchId=…` cuando la partida esté iniciada o finalizada. Se conservan `StateUpdated`, `ActionRejected`, `MatchEnded` y `RequestSnapshot`. Al reconectar, volver a suscribirse. Los avisos se envían tras confirmar la escritura y pueden perderse.
- Si dos pestañas intentan rotar la misma cookie de refresh, solo una recibe el reemplazo. La otra obtiene 401 sin modificar la cookie.

### Migración y pruebas

Se conservó el historial de EF Core. La migración incremental `MatchOwnershipAndStart` agrega los campos de propiedad, abandono y error de inicio, y los índices únicos para invitaciones y hashes de refresh. La migración siguiente, `ParticipantAbandonment`, copia la fecha de cierre al participante que abandonó cada duelo registrado y elimina el campo global. Si se revierte, el esquema anterior solo puede representar el último abandono en partidas cerradas por ese motivo. La migración `RemoveMatchStartErrorCode` elimina la columna de errores de inicio y descarta sus valores anteriores. La API aplica las migraciones al arrancar. Para aplicarlas por separado usá `dotnet ef database update --project src/GameHub.Api`. En una base existente verificá que no haya códigos pendientes ni hashes duplicados antes de actualizar.

Las partidas anteriores mantienen la marca de personalizada según su dueño al migrar. Los datos históricos desconocidos, como el creador original, quedan nulos. Las nuevas contraseñas de sala usan Identity. Para volver a ingresar por contraseña en salas privadas de desarrollo creadas con el formato anterior, recreá esas salas. Los enlaces pendientes siguen funcionando. Evitá registrar la ruta de invitación en el proxy.

Ejecutá `dotnet test GameHub.slnx -m:1` con PostgreSQL local disponible. Las pruebas crean y eliminan bases propias con prefijo `gamehub_tests_`. Se usa la conexión local de `appsettings.Development.json` o, si está definido, `POSTGRES_PASSWORD` para el usuario postgres en localhost. Se requieren permisos de creación de bases. La cobertura de esta etapa incluye servicios, rutas registradas, activación del hub y concurrencia en PostgreSQL. La sesión completa con clientes HTTP y SignalR corresponde a la etapa 3.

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
