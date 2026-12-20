# Partidas e integración con clientes

La API acepta invitados y usuarios registrados. Los ejemplos usan los valores numéricos de los enums de ASP.NET Core. Las [decisiones de diseño](decisiones.md) explican las reglas de participación y permisos.

## Operaciones de sala

| Operación | Contrato |
|---|---|
| `POST /api/matches/custom` | Crea una sala con el solicitante como dueño. Devuelve 201. `visibility` admite pública (0) o privada (1), con contraseña obligatoria para la privada. |
| `POST /api/matches/{id}/join` | Con `type: 0` ingresa como jugador. Si se omite `seat`, el motor lo elige. En 4 en línea toma el menor libre. En una privada se exige `password` para un nuevo ingreso. |
| `POST /api/matches/join-by-code/{joinCode}` | Mismo cuerpo. El código sustituye la contraseña. El enlace del cliente sigue siendo `/join?code={joinCode}`. |
| `POST /api/matches/{id}/start` | Sin cuerpo. Solo el dueño desde el mínimo. También sirve para reintentar si falla el motor. |
| `POST /api/matches/{id}/cancel` | Sin cuerpo. Dueño o admin en espera y solo admin en curso. Cierra sin ganador. |
| `DELETE /api/matches/{id}/leave` | Aplica el estado al procesar la solicitud. En espera libera la plaza. Si el inicio se confirmó primero, registra el abandono. En 4 en línea gana el rival. |

En este ejemplo, un jugador crea una sala privada y elige el asiento 2. Otro jugador ingresa por invitación desde una sesión distinta.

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

En 4 en línea, el segundo jugador completa el cupo e inicia con revisión 1. El asiento 1 mueve primero. Una desconexión conserva la plaza durante el plazo de reconexión.

Si falla la inicialización, la sala queda en `Pending` y el ingreso sigue confirmado. Solo la respuesta HTTP del intento fallido incluye `"startErrorCode": "core.initialization_failed"`. Tras confirmar la transacción, el grupo de la sala recibe `MatchUpdated` y `MatchStartFailed` con el siguiente contenido para el segundo evento.

```json
{"matchId":42,"code":"core.initialization_failed"}
```

El cliente puede mostrar el aviso al recibirlo. Las consultas, los reingresos y la reconexión no recuperan errores anteriores. El dueño puede reintentar con `POST /api/matches/{id}/start`.

Cada jugador que abandona conserva su asiento histórico y recibe una fecha UTC en `participants[].abandonedAt`. Repetir la salida o volver a consultar por id conserva esa fecha. Las acciones posteriores se rechazan con `core.player_abandoned` si la partida sigue activa.

## Acceso y tiempo real

- Solo el dueño recibe `joinCode` mientras la sala espera. Si sale, hereda el jugador más antiguo y se rota el código. Sin jugadores, la sala se cancela. Al iniciar, el enlace caduca para todos. Guardá el id de partida para volver a consultar el detalle. Repetir el ingreso por id como miembro conserva el asiento.
- `ownerId` identifica al participante y `creatorUserId` al usuario creador. El listado y el detalle incluyen `endReason` y `winnerSeats`. Solo los jugadores reciben `revision`. Quien abandona y deja una partida en curso vuelve a recibirla al cierre. El tablero se obtiene mediante el hub de juego.
- Los errores de negocio devuelven `{ "code": "..." }`. Los códigos HTTP son 400 para ajustes o juego inválidos, 403 para acceso o contraseña, 404 para partida o enlace inexistente y 409 para estado, cupo o asiento incompatibles. La validación de campos usa `ValidationProblem`.

### Suscripción y recuperación

1. Autenticá ambos hubs con el token del mismo usuario. Registrá los manejadores antes de abrir la conexión. En `/hubs/realtime` invocá `JoinMatchGroup(matchId)` y después consultá `GET /api/matches/{id}`. Repetí estos pasos al reconectar. Si el ingreso HTTP ya devolvió `Started`, abrí el tablero directamente.
2. Conectá a `/hubs/game?matchId=…` para esa partida. Cada conexión recibe un `StateUpdated` completo. Al reconectar usá el mismo id y esperá el estado antes de habilitar jugadas. Si falta, invocá `RequestSnapshot()`. Si se cortó la conexión durante una acción, recuperá el estado antes de decidir si corresponde otra jugada.
3. Aplicá el estado más reciente de cada partida. Ignorá revisiones menores y tratá las repetidas como duplicados. Cada revisión contiene el tablero completo, por lo que se puede saltar una intermedia. Si se pierde el último aviso, consultá el detalle HTTP al recuperar el foco o ante una espera inesperada y pedí el estado si la revisión cambió.

**Cambio incompatible** — El cliente debe pasar un tercer argumento a `SendAction`, la revisión del tablero sobre el que decidió jugar. Por ejemplo, para colocar una ficha en la primera columna usá `await game.invoke("SendAction", "PlacePiece", { column: 0 }, estado.revision)`. Si la revisión cambió, solo esa conexión recibe `ActionRejected` con `core.conflict` y el estado actualizado. La acción rechazada no modifica el tablero.

| Hub | Evento | Comportamiento del cliente |
|---|---|---|
| Sala | `MatchUpdated`, `MatchStarted`, `MatchCanceled` | Volver a consultar el detalle por `matchId`. Al iniciar, abrir el tablero. |
| Sala | `MatchStartFailed` | Mostrar el aviso de inicialización al recibirlo. |
| Juego | `StateUpdated` | Aplicar `status`, `revision`, `state`, `activeSeats` y `result`. El formato de `state` depende del motor. |
| Juego | `ActionRejected` | Leer `code` y usar `message` como respaldo. Solo lo recibe quien envió la petición. |
| Juego | `MatchEnded` | Aviso complementario de resultado. El cierre se recupera también con `StateUpdated`. |
| Hub de la fase actual | `PlayerDisconnected`, `PlayerReconnected` | Identificar al jugador por `matchId` y `userId`. Son avisos sin cuenta regresiva y no cambian la revisión. |

En juego (`status = 1`) usá `activeSeats` para habilitar los turnos. Al finalizar (`2`) o cancelar (`3`) queda vacío y el tablero es de solo lectura. Al finalizar, `result` contiene `reason` y `winnerSeats`. Al cancelar una partida iniciada se conserva el último tablero con `result: null`. Una sala cancelada antes de empezar nunca habilita el hub de juego.

Solo los jugadores de la partida pueden suscribirse, incluso si el solicitante es administrador. Al abandonar una partida que continúa, el usuario pierde ambas suscripciones en todas sus pestañas. Conserva el detalle público y recupera acceso al tablero al cierre. Un rechazo de `JoinMatchGroup` devuelve `core.not_participant` sin cerrar la conexión general. El hub de juego cierra conexiones sin permiso.

### Plazos de desconexión

- **En espera** cuentan las suscripciones a esa sala. La plaza se reserva al menos 2 minutos desde la creación, el ingreso o la pérdida de la última suscripción. `LeaveMatchGroup` desuscribe esa pestaña. Después de los 2 minutos todavía podés volver mientras la limpieza no haya retirado tu plaza. Si la partida empieza antes de la limpieza, contás como jugador y recibís el plazo completo de juego. La limpieza aplica la misma sucesión de dueño, rotación de código o cancelación que una salida.
- **En juego** cada participante tiene 60 segundos nuevos desde el inicio o desde que el servidor detecta la pérdida de su última conexión a ese tablero. Tener otra pantalla abierta en GameHub no conserva la plaza. Los turnos siguen vigentes. Al cumplirse los 60 segundos se rechaza el regreso al tablero en curso. El proceso periódico aplica el abandono individual según el motor en la siguiente revisión que corresponda.
- **Si todos están desconectados** se espera hasta el último vencimiento. Quien ya agotó su plazo no puede retomar. Si alguien vuelve a tiempo, se aplican los vencimientos de los ausentes. Si nadie vuelve, la partida se cancela sin ganador.
- **La salida HTTP es inmediata**. Los plazos solo cubren desconexiones. Se configuran como intervalos en `Disconnect:Pending` y `Disconnect:Started` de `appsettings.json`. Una única instancia mantiene los relojes en memoria. `Disconnect:CheckInterval` controla la frecuencia de revisión y vale `00:00:10` por defecto. La confirmación del resultado puede demorarse hasta la siguiente revisión más el tiempo de procesamiento. Al reiniciar recupera las partidas abiertas de PostgreSQL y otorga plazos completos. Los eventos no se almacenan para reenvío.

### Cómo procesa la API una desconexión

1. [MatchLifecycleService](../src/GameHub.Api/Application/Matches/Services/MatchLifecycleService.cs) confirma la escritura en PostgreSQL y llama a `MatchPresence.Update` para las partidas abiertas. Cada jugador nuevo recibe una hora límite. Al cambiar de sala a juego se reemplazan las conexiones y los plazos de la fase anterior.
2. [RealtimeHub](../src/GameHub.Api/Presentation/RealTime/RealtimeHub.cs) registra la suscripción a la sala pendiente. [MatchHub](../src/GameHub.Api/Presentation/RealTime/MatchHub.cs) registra la conexión al tablero iniciado. [MatchPresence](../src/GameHub.Api/Application/Realtime/MatchPresence.cs) mantiene por participante un conjunto de conexiones y una hora límite opcional. Con al menos una conexión válida, el límite queda vacío. Al perder la última se calcula uno nuevo.
3. [MatchDisconnectWorker](../src/GameHub.Api/Infrastructure/RealTime/MatchDisconnectWorker.cs) consulta la memoria cada 10 segundos por defecto. Para cada partida que requiere una decisión, `ExpireDisconnectedAsync` bloquea la fila de la partida en PostgreSQL, vuelve a leer sus participantes y comprueba qué plazos siguen vencidos.
4. En espera se retiran los participantes vencidos. En juego, si vencieron todos, se cancela. Si queda alguien conectado, se procesa el primer abandono vencido y se deja al motor decidir el resultado. Si el juego sigue, los demás vencimientos se vuelven a evaluar en la próxima pasada.
5. Tras confirmar el cambio, la API actualiza la presencia y envía los avisos. Al cerrarse la partida, `MatchPresence.Remove` retira sus plazos de memoria. El tablero permanece en PostgreSQL.

**Ejemplo con dos jugadores.** El servidor detecta la desconexión de Ana en el segundo 0 y la de Bruno en el 15. En el segundo 60 Ana ya no puede retomar. Si Bruno regresa en el 70, se procesa el abandono de Ana. Si nadie regresa antes del segundo 75, se cancela sin ganador. El instante límite determina si se acepta una reconexión, aunque la siguiente revisión periódica todavía esté pendiente.

Para verificar el recorrido con Kestrel, WebSockets y PostgreSQL local, ejecutá `dotnet test GameHub.slnx --no-restore -m:1 --filter FullyQualifiedName~RealtimeTests`. Esta etapa no requiere migraciones.

## Configuración y motores

La sala fija `gameModule`, `gameVersion`, `engineVersion`, `minPlayers`, `maxPlayers` y `maxDuration` al crearse. El listado y el detalle devuelven esos campos. Cambiar u ocultar el juego después permite seguir jugando con las reglas originales. El campo heredado `maxDuration` se conserva como dato. No se usa para limitar la duración de la partida, el turno ni la reconexión.

### Configuraciones de la sala

En `POST /api/matches/custom`, usá el identificador del vínculo que devuelve el juego en `configurations[].id`. Para `Select`, enviá como texto el ID de una opción de esa configuración. Por ejemplo, si el vínculo es 12 y la opción es 37, el cuerpo puede ser el siguiente.

```json
{
  "gameId": 1,
  "visibility": 0,
  "configurations": [{ "gameConfigurationId": 12, "value": "37" }]
}
```

Cada valor enviado tiene prioridad sobre su predeterminado. Si falta el valor, se usa el predeterminado incluso en configuraciones obligatorias. Sin ninguno de los dos, una opcional queda fuera de la respuesta y una obligatoria impide la creación. Se rechazan valores inválidos, repetidos, de otro juego o de ámbito de usuario. La validación del cuerpo puede devolver `ValidationProblem`. La validación de las reglas de configuración devuelve HTTP 400 con `InvalidSettings`.

La respuesta de partida y las consultas de `/api/match-configurations` incluyen los valores efectivos, también los predeterminados. Cada configuración incluye `displayName`, `dataType`, `order`, `optionName` y `optionDisplayName`. Los dos últimos corresponden a la opción elegida en un `Select`. Para mostrar la selección histórica usá esos campos. Los identificadores originales pueden haber dejado de existir en el catálogo.

Solo se pueden asociar configuraciones de ámbito `Match` a un juego. En desarrollo, la carga de ejemplo vincula `board-theme` al crear 4 en línea y respeta su desvinculación en arranques posteriores. Para cambiar una definición vinculada a ámbito de usuario, desvinculala primero. Al reemplazar opciones se conservan los IDs de las que mantienen su nombre técnico. Para usar una opción nueva como predeterminada, guardala primero y asigná como `defaultValue` el ID generado en texto.

### Motores y errores

En el catálogo, `version` identifica la revisión publicada del juego. La partida conserva ese dato en `gameVersion`. La combinación de `gameModule` y `engineVersion` selecciona el motor. Cada partida usa la combinación que guardó al crearse.

En `POST /api/games` y `PUT /api/games/{id}` hay que enviar `engineVersion` como entero no negativo. En `PATCH` se puede actualizar cualquiera de las dos versiones por separado. Por ejemplo, para publicar una revisión del juego que siga usando el mismo motor, enviá solo la versión de catálogo.

```http
PATCH /api/games/1
Content-Type: application/json
Authorization: Bearer {{adminToken}}

{"version": 5}
```

Si el juego usaba `connect-four` con `engineVersion` 1, las salas nuevas tendrán `gameVersion` 5 y seguirán usando el motor 1. Un cambio de predeterminados ya soportados tampoco requiere otro registro en la API. Al incorporar una configuración opcional, mantené el comportamiento anterior cuando falte en las partidas existentes.

Para reglas o formatos de estado incompatibles, registrá la nueva implementación de `IInternalGame` en `GameConnectionExtensions` con su propia `GameEngineKey`. Conservá las implementaciones anteriores mientras se necesiten, incluida la lectura de tableros finales.

El catálogo permite publicar un juego sin motor compatible. La creación requiere un juego visible, interno y disponible. El motor valida los límites, las combinaciones de configuración y los asientos. Puede ofrecer asientos no consecutivos. El agregado impide duplicados y controla el cupo. La aplicación guarda los cambios del motor antes de emitir eventos.

Si falta la versión exacta, las operaciones HTTP que la requieren devuelven 400 con `GameUnavailable`. El hub de juego envía `ActionRejected` con `core.game_unavailable` al jugar o pedir el estado. La partida se conserva intacta. Si la versión existe y falla su inicialización, se mantiene el comportamiento de `MatchStartFailed` descrito en las operaciones de sala.

### Migración de partidas existentes

`SeparateEngineVersion` se aplica después de `FreezeMatchSettings`. Inicializa `Games.EngineVersion` con la versión del catálogo y `Matches.EngineVersion` con la versión guardada en cada sala. Así conserva la selección de motor anterior aunque el catálogo haya cambiado. Al revertirla se pierden las versiones de motor independientes y la aplicación anterior vuelve a resolver por versión de catálogo.

La migración incremental `FreezeMatchSettings` conserva la referencia al juego y elimina la clave foránea desde los valores históricos hacia los vínculos editables del catálogo. La API la aplica al arrancar. Las pruebas la ejecutan en bases descartables, tanto vacías como con datos de la versión anterior.

Para partidas previas se copian el juego y las etiquetas disponibles al migrar. Se respetan los valores guardados sin inventar predeterminados históricos. Si ya faltaba una opción, su ID permanece en `value` y sus etiquetas quedan nulas. Para revertir la migración deben existir de nuevo los vínculos referenciados por las partidas. La reversión descarta los datos históricos que agregó la migración.

En instalaciones anteriores a `MatchOwnershipAndStart`, verificá que los códigos de invitación y los hashes de refresh sean únicos antes de actualizar. Las contraseñas de sala usan Identity. Si una sala privada de desarrollo conserva el formato anterior, recreala para volver a ingresar por contraseña.

Si la base es anterior a [AddGameMatchParticipant](../src/GameHub.Api/Migrations/20260826014442_AddGameMatchParticipant.cs), revisá los datos que debés conservar antes de arrancar la API. Esa migración elimina y vuelve a crear tablas. Probá la actualización sobre una copia antes de aplicarla a la instalación original.

Para aplicar las migraciones manualmente desde la raíz del proyecto, ejecutá `dotnet ef database update --project src/GameHub.Api`. En instalaciones antiguas consultá las [migraciones de EF Core](../src/GameHub.Api/Migrations/) antes de actualizar.
