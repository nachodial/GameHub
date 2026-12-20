# Despliegue con Docker Compose

En el servidor de producción, copiá la plantilla de Compose desde la raíz del repositorio. Los archivos privados de desarrollo y producción usan el mismo nombre para Compose. Si ya existe `docker-compose.yml`, verificá que corresponda al entorno antes de continuar.

```bash
cp -n docker-compose.production.yml docker-compose.yml
```

Creá el archivo privado `src/GameHub.Api/appsettings.Production.json` si todavía no existe. Usá este ejemplo como base y reemplazá los valores de ejemplo antes de iniciar el servidor. El resto de los valores se hereda de `appsettings.json`.

```json
{
  "ConnectionStrings": {
    "Postgres": "Host=postgres;Port=5432;Database=GameHub;Username=postgres;Password=TU_CONTRASEÑA",
    "Redis": "redis:6379"
  },
  "Jwt": { "Key": "" },
  "Cors": { "AllowedOrigins": ["https://juego.example.com"] }
}
```

- Configurá `POSTGRES_PASSWORD` en Compose y la misma contraseña en `ConnectionStrings:Postgres` del JSON privado. Un volumen ya inicializado conserva la contraseña anterior.
- Conservá los hosts internos `postgres` y `redis`. Completá `Cors:AllowedOrigins` con los orígenes del frontend.
- Generá una clave aleatoria de al menos 32 bytes para `Jwt:Key`, exclusiva de producción.
- Colocá la licencia válida de ImageSharp en `sixlabors.lic` en la raíz del repositorio. Compose la entrega a la compilación de Release como secreto de BuildKit.

Mantené **una sola instancia de la API**. Las conexiones y los plazos de [reconexión](partidas.md#plazos-de-desconexión) residen en memoria. Un reinicio da un plazo nuevo a los jugadores de partidas abiertas.

Para iniciar el conjunto de servicios, ejecutá desde la raíz del repositorio lo siguiente.

```bash
docker compose up
```

Solo la API publica un puerto, el 8080. Compose monta el JSON de producción en modo de solo lectura. Al arrancar, la API aplica las migraciones sin cargar datos de demostración. Para reconstruir la imagen tras cambios de código usá `docker compose up --build`.
