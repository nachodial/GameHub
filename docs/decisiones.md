# Decisiones de diseño de GameHub

Este documento explica las reglas que deben mantenerse al cambiar la plataforma o incorporar juegos. El [contrato de partidas](partidas.md) detalla la integración con clientes. El [trabajo pendiente](../TODO.md) recoge las cuestiones abiertas.

## Arquitectura

GameHub es un monolito modular con EF Core directo. Se priorizan las convenciones de .NET y las soluciones explícitas. Una capa, abstracción o dependencia nueva debe resolver un problema concreto.

| Componente | Responsabilidad |
|---|---|
| Presentación | Traducir HTTP y SignalR a operaciones de aplicación con identidad y datos explícitos. |
| Aplicación | Coordinar permisos, transacciones, revisiones y notificaciones. Devolver resultados tipados en el flujo de partidas. |
| Dominio | Mantener en `Match`, raíz del agregado, las transiciones y las invariantes comunes a todos los juegos. |
| Motor | Validar cupos, configuraciones, asientos y composición. Decidir turnos, jugadas, resultados y consecuencias del abandono individual. El adaptador puede usar `AppDbContext` y la aplicación confirma los cambios. |
| Infraestructura | Implementar persistencia, autenticación, comunicaciones y procesos en segundo plano. |

Los clientes usan operaciones explícitas de partida. Las escrituras administrativas directas de estado, participantes o configuraciones permitirían saltarse las reglas del agregado. Se admiten cambios incompatibles que mejoren el diseño si se documentan los reemplazos y el impacto en los clientes.

## Identidad y sesiones

- `User.Id` identifica al jugador desde su primera sesión como invitado. Registrar una cuenta vincula un `Account` al mismo usuario y sustituye el rol `Guest` por `Player`. Así se conservan perfil, plazas e historial.
- Consumir el token de actualización y guardar su reemplazo forman una transacción. La cookie nueva se emite después de confirmar. Ante dos intentos simultáneos, solo uno puede rotarla. El otro recibe 401 y deja intacta la sesión ganadora. El cierre de sesión comparte la regla de consumo único.
- Una persona puede jugar varias partidas a la vez. Cada partida admite una sola participación por usuario y una sola ocupación por asiento. PostgreSQL también garantiza esas restricciones.

## Catálogo, motores y configuración

El catálogo reúne las definiciones de juegos que administra la plataforma. El jugador elige un `GameId` y los ajustes de partida permitidos. Solo el administrador elige el motor desde el catálogo.

| Identificador | Significado |
|---|---|
| `Game.Version` | Revisión declarada del catálogo. Se copia a `Match.GameVersion`. |
| `(GameModule, EngineVersion)` | Clave de la implementación compatible. Varias revisiones del catálogo pueden compartirla. |
| `Match.Revision` | Versión del estado jugable de una partida concreta. |

**Cada motor elige su formato de persistencia.** Connect Four v1 guarda su tablero en `connect_four_s1.instances`. Si cambia la representación de forma incompatible, el motor nuevo puede mapear otras tablas dentro de la misma base PostgreSQL. Una versión compatible puede reutilizar un esquema existente. Las migraciones crean esas estructuras antes de activar el motor en el catálogo. El motor y el hub comparten el contexto de la operación para confirmar el estado interno, la revisión y el resultado en una sola transacción. Las versiones anteriores siguen disponibles mientras se necesiten para jugar o consultar tableros finales.

**La sala fija sus reglas al crearse.** Se conservan módulo, ambas versiones, cupos, duración heredada y valores efectivos. Así, ocultar el juego, editar sus definiciones o retirar opciones solo afecta a salas nuevas, incluso si las anteriores siguen esperando jugadores.

- El catálogo puede incluir un juego sin motor disponible. Crear una sala exige un juego visible con motor interno compatible. Las partidas existentes requieren su versión exacta, también para leer un tablero final. Si falta, la operación que la necesita falla y la partida queda intacta.
- Una opción compatible permite conservar el motor si su ausencia mantiene el comportamiento anterior. Los formatos o reglas incompatibles requieren otra versión y conservar la anterior mientras haya partidas que la necesiten.
- Solo se admiten configuraciones de ámbito `Match`. Se valida el valor explícito o, si falta, el predeterminado. Si faltan ambos, una obligatoria impide crear la sala y una opcional se omite. Un valor explícito inválido se rechaza. El motor puede validar combinaciones.
- Cada valor conserva los identificadores de origen, nombre técnico, etiqueta, tipo y orden. En `Select` se guarda el ID de la opción como texto junto con su nombre técnico y etiqueta para preservar la elección histórica.
- El cupo limita la cantidad de jugadores. Los asientos son identificadores positivos que pueden ser discontinuos. El motor elige uno si se omite. Una elección explícita inválida u ocupada se rechaza. El orden de llegada y el primer turno son independientes.

## Propiedad, acceso e invitaciones

- Las salas son personalizadas. El creador ocupa la primera plaza. El origen y `CreatorUserId` son históricos. `OwnerId` apunta al `Participant.Id` del dueño actual dentro de esa partida. Para autorizarlo se comprueba su `UserId`.
- Los usuarios autenticados ven salas públicas y privadas, participantes, estado y resultado. La privacidad restringe el ingreso. Una nueva incorporación por id a una privada requiere contraseña. Se rechaza crear salas `FriendsOnly`.
- La invitación permite entrar sin contraseña. Solo el dueño actual puede ver el código único. Se excluye de las búsquedas y conteos públicos. Cambiar de dueño lo rota. Iniciar o cancelar lo invalida para todos.
- Reingresar como miembro por id o por código vigente conserva el asiento y evita duplicar el inicio. Desde el inicio solo se vuelve por id. El rol de administrador por sí solo permite cancelar, sin conceder inicio, edición, código ni tablero.
- Se excluye el ingreso de espectadores, incluso por invitación. Si se habilita, observar no ocupará plaza ni dará derecho a heredar la sala. Dejar de observar nunca implicará rendirse.

## Ciclo de vida y concurrencia

| Situación | Decisión |
|---|---|
| Inicio | El dueño puede iniciar desde el mínimo. Completar un máximo finito inicia automáticamente, incluso al crear la sala. Sin máximo, el inicio es manual. Un inicio repetido autorizado conserva la instancia. |
| Salida en espera | Se libera la plaza. Si sale el dueño, hereda el jugador restante más antiguo. Sin jugadores, se cancela la sala y queda sin dueño. |
| Salida en juego | Se registra `AbandonedAt` una vez y se conserva el asiento histórico. El motor decide si la partida continúa. Quien abandona pierde el acceso en todas sus pestañas mientras siga en curso y recupera el tablero al cierre. |
| Cancelación explícita | En espera pueden cancelar el dueño o un administrador. En juego solo puede hacerlo un administrador. La salida del dueño en juego cuenta como abandono. |
| Cierre | Victoria, empate y abandono con resultado comparten el cierre competitivo. Una cancelación carece de ganador. Ambos cierres son definitivos, conservan el tablero si existía y dejan los turnos vacíos. |

**El orden de confirmación resuelve las operaciones de sala.** Un bloqueo breve por partida en PostgreSQL permite revalidar acceso, invitación, propietario, cupo y asiento. Si el inicio se confirma antes que una salida, esta cuenta como abandono aunque se haya solicitado en la sala.

La última plaza, la instancia y el inicio en revisión 1 se confirman juntos. Si un motor disponible falla al inicializar, se conserva la plaza en espera y se descarta el tablero parcial. El error se comunica solo en ese intento. El dueño puede reintentar el inicio. Repetir el ingreso no lo reintenta.

Las jugadas usan concurrencia optimista. Tablero, revisión y resultado se guardan juntos. Cada jugada válida incrementa una sola vez la revisión, incluso si gana. Un abandono durante el juego o una cancelación en curso también la incrementan. Un rechazo o un cambio de sala no la modifica. Ante conflicto se descartan los cambios locales y prevalece el estado confirmado.

## Sincronización y presencia

PostgreSQL conserva el estado recuperable. SignalR envía avisos transitorios después de confirmar los cambios. La sala usa `/hubs/realtime` y el tablero usa `/hubs/game`. Los permisos se comprueban al suscribirse y al recuperar el estado.

Cada actualización de juego incluye una lectura coherente del tablero, revisión, turnos y resultado. El cliente ignora revisiones antiguas y envía la revisión vista al jugar. Ante conflicto, solo la conexión solicitante recibe el rechazo y el estado vigente. Al reconectar se recupera el estado antes de repetir una acción de resultado desconocido.

Una única instancia de API mantiene en memoria las conexiones y los plazos por partida, participante y fase. Basta una pestaña o dispositivo válido de esa fase. Se avisan desconexiones y regresos sin publicar una cuenta regresiva. Al reiniciar se otorgan plazos completos para evitar penalizar una caída del servidor.

| Fase | Política de reconexión |
|---|---|
| Sala pendiente | La reserva de 2 minutos es un mínimo. Se puede volver hasta que la limpieza retire la plaza. Si el juego empieza antes, todos reciben el plazo de juego. |
| Juego iniciado | El plazo de 60 segundos es estricto. Se rechaza un regreso tardío aunque la limpieza aún no haya pasado. Durante la espera siguen habilitadas las jugadas válidas. |
| Todos desconectados en juego | La plataforma espera al último vencimiento. Si nadie vuelve a tiempo, cancela sin ganador. Si alguien vuelve, se respetan los plazos originales de los ausentes y el motor resuelve los abandonos individuales. |

Los plazos cuentan desde la entrada en cada fase o desde que el servidor detecta la pérdida de la última conexión válida. La revisión periódica se ejecuta cada 10 segundos por defecto. Los tres intervalos son configurables. La salida explícita tiene efecto inmediato.

## Criterios para cambios futuros

Estas orientaciones aún requieren diseño o implementación.

- **Tiempo de juego.** Descartar un límite global. El campo heredado `MaxDuration` no activa cierres. Una duración opcional por partida, la inactividad y los límites por turno dependerán del juego y su configuración. Una partida puede permitir tiempo libre para pensar.
- **Propiedad.** Si el dueño abandona y la partida continúa, conservar al creador como dato histórico y definir quién asume la propiedad vigente. Hoy solo hay sucesión en espera.
- **Historial y penalizaciones.** Cada motor decidirá si conserva acciones individuales. Distinguir la salida voluntaria del abandono por desconexión permitirá definir penalizaciones diferentes. Hoy ambos registran la misma marca de abandono.
- **Versionado.** La orientación es incrementar `Game.Version` ante cambios significativos del catálogo. Falta acordar el criterio y quién lo aplica. La versión del motor sigue dependiendo de la compatibilidad.
