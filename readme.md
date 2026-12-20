# GameHub

GameHub es el backend de una plataforma de juegos multijugador. Permite jugar como invitado, crear salas públicas o privadas e invitar a otros jugadores. Al registrar una cuenta, el jugador conserva su perfil y sus partidas.

Actualmente se puede jugar a **4 en línea** entre dos jugadores. Los clientes usan la API HTTP para gestionar la sesión, consultar el catálogo y entrar a las salas. SignalR comunica los cambios de la sala y las jugadas en tiempo real.

## Arquitectura

GameHub es un monolito modular construido con .NET 10 y ASP.NET Core Minimal APIs. La plataforma gestiona usuarios, salas y el ciclo de vida de las partidas. Cada motor define los turnos, las jugadas válidas y las condiciones de victoria de su juego.

El proyecto se organiza en cuatro capas. Dentro de cada una, el código se agrupa por funcionalidad.

| Capa | Responsabilidad |
| --- | --- |
| [Presentation](src/GameHub.Api/Presentation/) | Recibe solicitudes HTTP y mensajes de SignalR y devuelve los resultados al cliente. |
| [Application](src/GameHub.Api/Application/) | Coordina los casos de uso, la validación de solicitudes y la ejecución de los motores. |
| [Domain](src/GameHub.Api/Domain/) | Define las entidades y las reglas de negocio de la plataforma. |
| [Infrastructure](src/GameHub.Api/Infrastructure/) | Integra PostgreSQL mediante EF Core, Redis, autenticación JWT y notificaciones en tiempo real. |

[Program.cs](src/GameHub.Api/Program.cs) configura los servicios y las rutas. Por ejemplo, el módulo de partidas agrupa los [endpoints HTTP](src/GameHub.Api/Presentation/Api/Matches/) y los [casos de uso](src/GameHub.Api/Application/Matches/) en carpetas llamadas `Matches` dentro de sus respectivas capas.

## Desarrollo local

Necesitás el **SDK de .NET 10** y **Docker con Compose**. La API corre en tu máquina con recarga automática. Docker levanta PostgreSQL y Redis.

### Configuración inicial

Desde la raíz del repositorio, copiá las plantillas y restaurá las dependencias.

```bash
cp -n docker-compose.development.yml docker-compose.yml
cp -n src/GameHub.Api/appsettings.Development.example.json src/GameHub.Api/appsettings.Development.json
dotnet restore GameHub.slnx
```

Elegí una contraseña para `POSTGRES_PASSWORD` en `docker-compose.yml`. En `src/GameHub.Api/appsettings.Development.json`, completá los siguientes valores.

| Campo | Valor |
| --- | --- |
| `ConnectionStrings:Postgres` | `Host=localhost;Port=5432;Database=GameHub;Username=postgres;Password=TU_CONTRASEÑA` con la misma contraseña de Compose. |
| `Jwt:Key` | Una clave aleatoria de al menos 32 bytes. Podés generarla con `openssl rand -base64 32`. |

La [plantilla de desarrollo](src/GameHub.Api/appsettings.Development.example.json) ya apunta a Redis en `127.0.0.1:6379`. Git ignora ambos archivos locales.

### Iniciar la API

Para iniciar el entorno desde la raíz del repositorio, ejecutá ambos comandos.

```bash
docker compose up postgres redis -d
cd src/GameHub.Api && dotnet watch run
```

Al arrancar, la API aplica las migraciones y carga datos de ejemplo en desarrollo. Podés comprobar que responde en [localhost:5045/health](http://localhost:5045/health) y explorar los endpoints en [Scalar](http://localhost:5045/scalar/v1).

### Compilar y ejecutar las pruebas

Ejecutá la compilación y las [pruebas](tests/GameHub.Api.Tests/) desde la raíz del repositorio.

```bash
dotnet build GameHub.slnx
dotnet test GameHub.slnx -m:1
```

Las pruebas de integración necesitan PostgreSQL local en ejecución y permisos para crear y eliminar bases de datos de prueba.

## Documentación

- [Decisiones de diseño](docs/decisiones.md)
- [Partidas e integración con clientes](docs/partidas.md)
- [Despliegue con Docker Compose](docs/despliegue.md)
