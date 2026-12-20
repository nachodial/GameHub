# GameHub · Relevamiento técnico inicial

19 de diciembre de 2026 · Base `ec1f941` y cambios locales preexistentes en los dos `.csproj` · .NET SDK 10.0.405

> **Documento histórico.** Los hallazgos y las líneas de código corresponden a la base indicada arriba. Las etapas 1 a 3 resolvieron los bloqueos de inicio y activación del hub, aislaron las bases de prueba e incorporaron la recuperación con clientes reales. Las decisiones vigentes están en [REFINAMIENTO.md](REFINAMIENTO.md), el contrato en [docs/partidas.md](docs/partidas.md) y el trabajo pendiente en [TODO.md](TODO.md).

## Decisiones confirmadas durante el relevamiento

- **Primer hito** — 4 en línea 1 vs. 1 con invitados y reconexión. La conversión a cuenta debe conservar la identidad. Equipos y ejecución externa quedan fuera de este primer recorrido.
- **Inicio de partidas personalizadas** — el dueño puede iniciar al alcanzar el mínimo de jugadores. Al alcanzar el máximo, la partida empieza automáticamente. En 4 en línea ambos valores son 2, de modo que el segundo jugador completa la sala y dispara el inicio. Los espectadores no ocupan plazas de jugador.

## Lectura rápida

**El motor de 4 en línea ya tiene una base comprobable. El recorrido desde la sala hasta el primer movimiento está bloqueado en dos puntos independientes.** El cambio a `Started` llega demasiado pronto al servicio que debe autorizarlo y el contenedor de dependencias no consigue construir el hub de juego. Las pruebas existentes pueden pasar sin recorrer ninguno de esos puntos.

La inversión con mayor retorno es conseguir que dos invitados creen una partida, se unan, empiecen, jueguen, se reconecten y vean el mismo resultado. Usaría ese recorrido como condición de aceptación de cada cambio posterior. En paralelo hay que aislar la infraestructura de pruebas y resolver la compilación Release antes de distribuir una imagen.

| Prioridad | Decisión sugerida | Evidencia |
|---|---|---|
| P0 · juego | Corregir el inicio y la activación de `MatchHub` en dos cambios pequeños | M01 y M02, reproducidos |
| P0 · pruebas | Aislar la base efímera antes de correr la suite completa en una máquina compartida | T01, lectura del SQL |
| P0 · entrega | Resolver la dependencia de ImageSharp para Release y probar la publicación | O01, reproducido |
| P1 · consistencia | Separar salida de espectador, abandono, cancelación y cambios administrativos. Unificar la concurrencia | M03–M08 |
| P1 · acceso y datos | Alinear invitaciones, sesiones, permisos de grupos y configuración de entorno antes de abrir el servicio | I01–I03, A01–A04, R01 |
| P2 · evolución | Consolidar contratos, documentación, catálogo, rendimiento y operación a partir de pruebas | C01–C04, D01–D03, O02–O05 |

P0 bloquea la actividad indicada. P1 puede producir resultados incorrectos o incumplir un contrato. P2 reduce deuda y facilita evolución. Son prioridades propuestas para iterar. Cada referencia a código es relativa a [src/GameHub.Api](src/GameHub.Api/) salvo indicación expresa.

## Alcance y comprobaciones

Se revisaron la solución, los documentos versionados, los proyectos y dependencias, las rutas HTTP, los hubs, los servicios, las entidades, los mapeos de EF, el historial de migraciones, la semilla, los comandos, los archivos de operación y las pruebas. El inventario tiene 194 archivos C# versionados, incluidos 17 de migraciones y 9 de pruebas. Los últimos cambios se concentran en perfil, listados, desconexión, pruebas, revisión de partida y separación del juego en tiempo real. Este informe cubre el backend presente en el repositorio. No se evaluó un cliente desplegado.

| Comprobación | Resultado | Qué demuestra |
|---|---|---|
| `dotnet build GameHub.slnx --no-restore -m:1` | Debug correcto, 32 advertencias y 0 errores | Compila con los paquetes locales y los cambios en los proyectos. La primera ejecución sin `-m:1` terminó sin diagnóstico útil |
| Pruebas filtradas de motor y resultado | 22 correctas, 0 fallidas, 0 omitidas dentro del filtro | Reglas locales, diagonales, empate, victoria en la última celda y aplicación del resultado |
| `dotnet build src/GameHub.Api -c Release --no-restore -m:1` | Falló en el target de SixLabors.ImageSharp 4.1.3 | Falta la licencia que exige el paquete en este entorno |
| Programa temporal en /tmp con el ensamblado Debug y los registros reales de base, juegos y SignalR | Falló la activación del hub, la transición devolvió 409 y resolver asiento sin partida lanzó una excepción | Reproducción aislada de M01, M02 y M03. No se hizo una petición HTTP ni una conexión SignalR real |
| Modelo de EF y generación de SQL sin conexión | `HasPendingModelChanges() == false`, ocho migraciones, sin índice de `JoinCode` | El modelo coincide con su snapshot. No acredita el estado de una base instalada |

Para repetir las pruebas sin base de datos después de compilar en Debug, desde la raíz

```bash
dotnet test GameHub.slnx --no-build -m:1 \
  --filter 'FullyQualifiedName~ConnectFourEngineTests|FullyQualifiedName~MatchLifecycleTests'
```

**Límites.** Quedaron sin ejecutar los 18 métodos de prueba que usan PostgreSQL. El acceso al daemon Docker estaba restringido y la limpieza de la suite apunta a una base distinta de la prevista (T01). Tampoco se ejecutaron migraciones reales, el stack completo, pruebas de carga ni una restauración limpia de NuGet. Se distinguieron comprobaciones aisladas, comportamientos deducibles del código y riesgos pendientes de integración. No se modificaron los proyectos ni los datos.

## Arquitectura y patrones a conservar

| Área | Responsabilidad actual | Qué conservar o reforzar |
|---|---|---|
| `Program.cs`, `Infrastructure/Extensions` | Composición, registro de dependencias, middleware, migraciones, CLI | Un único lugar para entender el arranque. Probar que se pueden crear los adaptadores reales |
| `Presentation/Api`, `Presentation/Filters` | Ocho grupos HTTP. Adaptan parámetros, políticas y validación | Grupos pequeños por funcionalidad. Mantener las reglas comunes fuera de cada endpoint |
| `Application/Auth`, `Users` | El usuario existe antes de tener cuenta. El registro conserva su identidad | Mantener `User.Id` como identidad de juego durante toda la sesión. Probar la conservación de avatar, partidas y roles |
| `Application/Games`, `Configuration`, `GameConfigurations`, `MatchConfigurations` | Catálogo, definiciones, asociaciones y valores | Validadores por tipo y restricciones de unicidad en base. Definir qué pasa cuando cambia una definición ya utilizada |
| `Application/Matches`, `Participants` | Creación, ingreso, salida, administración y resultado | Mantener separados participación y ciclo de vida. Aplicar las mismas reglas desde administración |
| `Application/GameEngines` | `IInternalGame` por clave, adaptador de 4 en línea, motor en memoria | El motor decide jugadas. El adaptador traduce acciones. El pipeline guarda y notifica. Buena base para agregar otro juego |
| `Presentation/RealTime`, `Infrastructure/RealTime` | Presencia, sala, acciones, notificaciones y recuperación | Separar el tráfico general del estado de juego. Mantener el mismo DTO para el estado inicial y las actualizaciones |
| `Domain`, `Infrastructure/Data` | Entidades, enums, relaciones, restricciones y persistencia | Índices únicos por participante y asiento, revisión de partida y `xmin` del tablero. Probarlas con PostgreSQL |

### Qué significa aquí la separación por capas

El README describe dependencias hacia el dominio. Hoy hay un único proyecto de producción con separación por carpetas. `Application` usa `AppDbContext`, `HttpContext`, `ClaimsPrincipal`, `IResult` y extensiones de infraestructura. `Account` hereda de Identity. Parte de la coordinación del juego está en `Infrastructure/RealTime/GameActionPipeline.cs`. Es una arquitectura pragmática con dependencias cruzadas. La consecuencia práctica es que probar una transición completa requiere montar componentes que el motor puro no necesita.

Recomiendo mantener un monolito modular. Primero extraería las reglas compartidas de estado y participación como métodos independientes de HTTP. Usaría resultados tipados como `GameActionOutcome.Applied/Rejected` y traduciría a HTTP o SignalR en los adaptadores. Conservaría EF donde ya resuelve consultas y transacciones. No hay evidencia que justifique introducir repositorios genéricos, MediatR, microservicios o una separación por ensamblados en esta iteración.

## Partidas y motor

### M01 · P0 · El inicio se rechaza a sí mismo — reproducido

[MatchService](src/GameHub.Api/Application/Matches/Services/MatchService.cs#L206) asigna el estado solicitado en PATCH. PUT hace lo mismo en `UpdateMatchProperties` (línea 276). Después, `PrepareStartIfTransitionAsync` comprueba la transición y envía la partida ya marcada como iniciada a [PrepareStartAsync](src/GameHub.Api/Application/Matches/Services/MatchLifecycleService.cs#L27). Su primera guarda devuelve 409. Ambas creaciones fijan `Pending` y el grupo de rutas carece de otra acción de inicio.

El programa temporal invocó el helper con estado anterior `Pending`, destino `Started`, juego y dos jugadores. Devolvió 409. Como control, el servicio recibió una partida todavía pendiente con dos jugadores y el módulo registrado y la preparó sin error.

**Cambio.** Pasar la intención de iniciar sin modificar el estado original. El servicio de ciclo de vida valida origen, participantes, asientos y módulo, crea la instancia, marca `Started` y asigna revisión 1. Guardar todo junto y emitir `MatchStarted` después. Conservar la protección contra doble inicio. Un endpoint explícito de inicio facilita separar permisos del dueño y del administrador.

**Aceptación.** Dos jugadores válidos obtienen un tablero vacío, asiento 1 activo, una sola instancia y revisión 1. Un intento repetido o simultáneo no crea otra instancia. Si falta un jugador, el estado sigue pendiente y no se publica nada.

### M02 · P0 · El hub de juego no se puede crear — reproducido

[MatchHub](src/GameHub.Api/Presentation/RealTime/MatchHub.cs#L20) solicita la clase concreta `MatchBroadcaster`. [GameConnectionExtensions](src/GameHub.Api/Infrastructure/Extensions/GameConnectionExtensions.cs#L19) registra solo `IMatchBroadcaster` con esa implementación. `ActivatorUtilities.CreateInstance<MatchHub>` falló al resolver el parámetro. La interfaz ya incluye rechazo y envío de snapshot. Inyectarla en el hub es suficiente para esa dependencia.

**Aceptación.** Crear ambos hubs con los registros de la aplicación. Conectar dos clientes autenticados a `/hubs/game?matchId=…`, recibir el estado inicial y comprobar el rechazo de una jugada fuera de turno solo para quien la envió.

### M03–M08 · P1 · Reglas de participación e integridad

| ID | Evidencia e impacto | Corrección y prueba mínima |
|---|---|---|
| M03 | `MatchParticipationService.Join` línea 36 resuelve asiento antes de comprobar existencia. Con jugador sin asiento y partida ausente, `NextAvailableSeat` desreferencia null. Se reprodujo `NullReferenceException` en el helper | Devolver 404 antes de calcular asiento. Cubrir jugador con y sin asiento y espectador. Unificar la parte común de ambos joins preservando la idempotencia por código |
| M04 | `Leave` despacha a todo participante de una partida iniciada a `ForfeitAsync`. Un espectador que sale puede terminar la partida y declarar ganadores a ambos jugadores | Separar dejar de observar de rendirse. Salir como espectador debe mantener tablero, turno, revisión de juego y estado. En 1 vs. 1 solo gana el rival del jugador que abandona |
| M05 | `ForfeitAsync` muta la entidad a `Finished` antes de guardar. Tras conflicto, el bucle de `LeaveStartedMatchAsync` consulta con el mismo contexto y seguimiento. Puede recuperar el objeto modificado localmente y responder éxito aunque el rival solo haya movido | Descartar los cambios fallidos y recargar el agregado en un contexto limpio. Probar dos escritores y consultar el resultado desde un tercero |
| M06 | Los índices únicos impiden duplicar usuario o asiento, pero un ingreso o salida que solo escribe `Participant` no comprueba `Match.Revision`. Un inicio y una salida pueden validar listas distintas | Coordinar las mutaciones de sala sobre la misma fila, mediante versión de sala o bloqueo transaccional breve. Probar inicio contra salida e ingreso contra cancelación. Separar la versión de sala si se quiere mantener el inicio en revisión 1 |
| M07 | `CreateCustom`, `Create` y `Delete` requieren dos guardados por el ciclo de claves entre dueño y participante. Un fallo intermedio puede dejar una sala sin dueño. `IsCustomMatch` se calcula a partir de ese dueño cambiante | Usar una transacción explícita cuando haya dos guardados. Distinguir origen de la partida y propietario actual si el origen debe perdurar. Simular fallo del segundo guardado |
| M08 | PUT/PATCH pueden cambiar juego, estado o fecha final sin aplicar resultado coherente. `ParticipantService` puede mover al dueño a otra partida o cambiar jugadores en curso. `EnsureSeats` rellena vacíos, pero no valida máximos ni los asientos concretos admitidos por el módulo | Enrutar escrituras administrativas por las mismas reglas. Para 4 en línea exigir exactamente asientos 1 y 2 al iniciar. Impedir reaperturas accidentales, cambios de módulo en curso y propietarios de otra sala |

### Cómo aplicar el inicio acordado

1. Compartir un solo caso de uso entre inicio manual, ingreso por id e ingreso por código. Identificar al dueño por `Match.OwnerId == Participant.Id` y comprobar el `UserId` de ese participante. Comparar directamente `OwnerId` con el usuario autenticado mezcla dos identificadores distintos.
2. En el ingreso, incorporar al nuevo jugador a la colección antes de contar y preparar la partida. Para un máximo finito alcanzado, persistir plaza, partida y tablero como una unidad. Si el motor falla, proponer que se revierta también el último ingreso y se informe el error. El reingreso idempotente por código no vuelve a iniciar.
3. En el inicio manual, verificar que el solicitante es el dueño y se alcanzó el mínimo. Con máximo nulo solo rige el inicio manual. Si un futuro juego admite un único jugador y se llena al crearlo, evaluar la misma condición durante la creación.
4. Coordinar los dos disparadores en base de datos. Si compiten, la segunda operación debe reconocer la transición ya confirmada. Publicar una sola vez el inicio tras guardar. Los clientes que estaban en la sala deben recibirlo y el que acaba de ingresar debe poder conocer el estado por la respuesta HTTP aunque todavía no esté suscrito.

### Transiciones de referencia

| Estado | Operación | Efecto esperado |
|---|---|---|
| Pending | Unirse o salir | Actualizar la sala. Si sale el dueño, elegir sucesor con orden explícito o cancelar cuando no queden jugadores |
| Pending | Iniciar | Dueño desde el mínimo o automático al completar plazas. Crear estado una vez y anunciar inicio |
| Started | Jugar | Validar participante, asiento y turno. Persistir jugada y revisión juntas. Una acción rechazada no cambia la revisión |
| Started | Desconectarse | Conservar la plaza para reconexión. Tratar un eventual vencimiento como regla separada |
| Started | Abandonar como jugador | Conservar historial, fijar fecha, causa y ganador, vaciar asientos activos y emitir resultado |
| Finished / Canceled | Repetir una solicitud | Devolver el resultado existente o un conflicto definido. Nunca reabrir implícitamente |

El actual `ForfeitAsync` elige a todos los otros jugadores. Solo es adecuado para un duelo. En juegos por equipos la regla debe pertenecer al módulo y conocer los equipos. `Game.MaxDuration` y `MatchEndReason.Timeout` existen, pero no se encontró un proceso que aplique vencimientos. Para `MaxPlayers == null` se propone mantener el inicio manual desde el mínimo.

## Invitaciones, identidad y perfil

### I01 · P1 · Garantías del código de invitación

La lista pública de privadas es una decisión explícita del proyecto. El código concede acceso directo y debe tratarse como una credencial. `MatchMapper` lo omite por defecto y `JoinByCode` es idempotente para miembros. Conviene preservar ambas cosas.

- `MatchService.CanSeeJoinCode` incluye a administradores ajenos. `AGENTS.md` limita el código a participantes. Las respuestas de escritura administrativa también usan `includeJoinCode: true`. Unificar la política y probarla para cada respuesta. Por defecto, aplicar la regla documentada.
- `MatchQueryExtensions.ApplySearch` busca dentro de `JoinCode` antes de aplicar el mapper. El resultado y el conteo de una búsqueda pública dependen del secreto. Retirar ese campo del buscador general. Reservar la búsqueda exacta para el ingreso.
- `MatchEndpoints` incluye el código en la ruta y `Program.cs` habilita registro de solicitudes. Revisar la redacción de rutas en aplicación y proxy, y considerar enviar el código en el cuerpo. Probar con una marca ficticia que no quede registrada. Evitar registrar también tokens de los hubs.
- La generación usa un GUID en custom. El modelo y el SQL carecen de índice único. Revisar duplicados antes de migrar, agregar índice único para códigos presentes y manejar colisiones. Documentar cuándo se invalida una invitación.

### I02 · P1 · Las distintas rutas no conservan las mismas condiciones

| Ruta | Código y contraseña actuales |
|---|---|
| POST custom | Siempre genera código, ignora el campo homónimo del DTO y exige contraseña en privadas mediante FluentValidation |
| POST administrativo | Exige código en el validador para privadas, guarda null y fuerza Pending aunque el DTO acepte otro estado. Permite contraseña ausente |
| PUT / PATCH administrativo | En partidas no privadas limpia el código, incluso en un PATCH de otro campo. En privadas permite que la contraseña quede sin definir |
| Ingreso por id | `PasswordMatches` considera válido un hash ausente. Se pierde la garantía de contraseña si la partida privada se creó por otra vía |
| Ingreso por código | Busca por la ruta y omite contraseña por diseño. El campo `JoinCode` del cuerpo no decide el ingreso |

Centralizar generación, conservación y revocación. Validar la entidad resultante también en PATCH. Una privada sin credencial válida debe rechazar ingreso por id. Definir tratamiento de filas antiguas antes de endurecer el esquema. Para contraseñas elegidas por personas, usar el mecanismo de hash de contraseñas de Identity con formato versionado en lugar del SHA-256 directo duplicado en los dos servicios.

**I03 · P1.** `FriendsOnly` está disponible como valor pero todavía no hay amistades ni controles asociados. Mientras dure el MVP conviene evitar ofrecerlo como restricción efectiva. El catálogo oculta juegos con `Hidden`, mientras el listado y el ingreso a partidas existentes siguen otros criterios. Decidir si ocultar solo evita nuevas partidas o también afecta a las existentes. Mantener la posibilidad de recuperar una partida válida.

### A01–A04 · P1 · Sesiones y cuentas

**A01. Conservar la identidad del invitado.** `AuthService.RegisterAsync` enlaza la cuenta al mismo usuario y cambia roles dentro de una transacción. Verificar que `sub`, perfil, asientos y conexiones se conservan y que `/me` refleja Player. El JWT emite uno o más claims `role` y `UserDto` devuelve `roles`. Corregir la descripción de AGENTS. La política llamada Guest también admite Player y Admin.

**A02. Hacer atómica la rotación.** `TokenService.ConsumeRefreshToken` lee y marca revocación en memoria. `RefreshTokenConfiguration` solo indexa el hash. Dos solicitudes concurrentes podrían aceptar la misma lectura. Consumir condicionalmente un único registro vigente y persistir el reemplazo dentro de la misma transacción. Emitir la cookie después del éxito. Probar refresh simultáneo, refresh contra logout, token vencido y fallo de guardado. Mantener la cookie HttpOnly, Secure y con ruta acotada. Probarla con los orígenes y HTTPS reales del cliente.

**A03. Definir el cambio de identidad y la retención.** El registro conserva el refresh del invitado. El login emite otro sin revocar la sesión invitada anterior. Definir qué sesiones deben sobrevivir a cada operación y rotar al elevar permisos. Logout revoca el refresh presentado, el JWT emitido conserva su vigencia. No borrar automáticamente invitados con partidas históricas sin acordar retención y revisar cascadas. Implementar limpieza por lotes de tokens vencidos y limitar frecuencia en anónimo, registro, login e ingresos.

**A04. Hacer coincidir políticas y datos.** `EmailConfirmed` se fija en true al registrar y `UserService.Update` modifica el correo directamente sin reverificarlo. Distinguir formato, propiedad del correo y estado confirmado. Registro admite apodos de 64 caracteres, perfil 50. Se compara ignorando mayúsculas en servicios pero el índice único usa el texto original. Acordar normalización, persistir la misma clave y probar escrituras simultáneas. Unificar mensajes y requisitos de contraseña entre FluentValidation e Identity.

`NicknameGenerator` dedica dos de tres formatos a conjuntos de solo 100 y 400 combinaciones. `RegisterGuest` reintenta cinco veces ante cualquier `DbUpdateException` y escribe la cookie antes de cada guardado. Aumentar la variedad, reintentar únicamente la restricción esperada y medir conflictos reales.

### A05 · P1 · Avatares

`UserService` identifica el formato, limita tamaño y dimensiones, recorta, elimina EXIF, genera WebP y compensa si falla la base. Es una buena secuencia. `LocalFileStorageService` depende de `WebRootPath` antes de crear el directorio. El repositorio ignora `wwwroot/`, el directorio no estaba presente y el host temporal sin ese directorio devolvió null. **Riesgo pendiente de prueba HTTP** en un checkout limpio. Configurar un directorio escribible y servido desde el arranque. Compose no reserva volumen para avatares. Comprobar subida, lectura, reemplazo y recreación del contenedor. Diferenciar el límite de bytes del archivo del tamaño total del formulario multipart.

## Tiempo real y recuperación

**Contrato a mantener.** `/hubs/realtime` cuenta usuarios distintos por identidad, admite varias pestañas y recibe `JoinMatchGroup(matchId)`. `/hubs/game` toma el identificador al conectar y ofrece `SendAction` y `RequestSnapshot`. El módulo recibe `PlacePiece` con columna de 0 a 6. `GameActionPipeline` valida participante, estado y asiento, persiste antes de emitir, y distingue rechazo de jugada y conflicto. El tablero se copia antes de reasignarlo. El comentario de `ConnectFourInstanceConfig` que habla de mutación en sitio quedó viejo.

| ID | Hallazgo | Acción y comprobación |
|---|---|---|
| R01 · P1 | Los grupos de ambos hubs son independientes aunque compartan nombre. `SignalRMatchGroupManager` solo quita conexiones de `RealtimeHub`. `MatchHub` admite conexión en Pending y comprueba participación al conectar, pero no al pedir snapshot. Al salir de la sala pueden quedar suscripciones de juego | Registrar y retirar conexiones en ambos hubs o limitar el acceso al juego a estados válidos. Revalidar lectura, cubrir expulsión administrativa y salida con dos pestañas. Una conexión retirada no debe recibir actualizaciones posteriores |
| R02 · P1 | Al cancelar por salida del dueño, se emite `MatchUpdated` en vez de `MatchCanceled`. Cambios sin transición pueden quedar sin evento. El fin normal se comunica por el hub de juego y el abandono también actualiza la sala | Definir una matriz única de operación, audiencia y evento. Probar como observador del lobby y como jugador |
| R03 · P1 | `BroadcastStateAsync` y `BroadcastEndedAsync` ocurren después de guardar y reciben el token de la conexión que jugó. Una desconexión o error posterior al guardado puede dejar al otro cliente desactualizado | Separar cancelación de la petición y notificación posterior al commit, con tiempo limitado y registro de fallos. Recuperar por snapshot. Evaluar una cola persistente solo si la entrega garantizada se vuelve requisito |
| R04 · P1 | En recuperación se lee la partida y después el tablero en consultas diferentes. Una jugada entre lecturas podría combinar revisión anterior y tablero nuevo. Un snapshot inicial fallido solo genera un log | Probar lectura concurrente, usar lectura consistente o verificar revisión y repetir. Definir espera máxima del cliente y reintento explícito |
| R05 · P2 | Presencia y registro de conexiones viven en memoria. `ConnectedUsersPresence` espera el envío de SignalR mientras mantiene un semáforo global | Para el MVP documentar una instancia. Medir esperas y separar actualización de estado de envío conservando orden. Redis registrado como caché no distribuye grupos ni presencia |

**Regla de reconexión propuesta.** Volver a autenticar si corresponde, reingresar al grupo de sala y consultar el detalle. Reconectar al hub de juego con la misma partida. Usar `StateUpdated` como estado completo, aplicar la revisión más reciente e ignorar retrocesos. Si no llega un estado o se recibe conflicto, solicitar snapshot. En el final usar `result` y `activeSeats` vacíos para deshabilitar jugadas. El campo `turn` del tablero por sí solo puede seguir señalando un color. Evitar reproducir a ciegas una acción cuyo resultado se desconoce.

## Catálogo, configuraciones y consultas

- **C01 · P1.** El catálogo admite claves de módulo libres y `ExternalService`. Solo se registra un `IInternalGame`. `ForwardingActionHandler` lanza `NotImplementedException` y `MatchBroadcaster` siempre solicita un juego interno. Validar disponibilidad al publicar o iniciar, mantener modos incompletos fuera del catálogo jugable y dar error de negocio para una clave desconocida. Inmovilizar módulo y versión utilizados por partidas activas.
- **C02 · P1.** `BuildConfigurations` valida los valores enviados, pero acepta una colección vacía sin resolver `Required` ni `DefaultValue`. `GameConfigurationService.Validate` comprueba existencia sin distinguir `User` y `Match`. `ConfigurationValueService` no aparece registrado ni expuesto. Definir quién resuelve valores efectivos, rechazar ámbitos incompatibles y probar omisión, valor inválido y valor por defecto.
- **C03 · P1.** `SelectConfigurationValueValidator` reconoce identificadores de opción guardados como texto. `ConfigurationService.Replace` elimina y recrea opciones. Se pueden perder referencias lógicas aunque se conserve el nombre. `GameService.Replace` recrea vínculos que pueden estar protegidos por claves foráneas de partidas. Aplicar diferencias conservando identificadores, impedir cambios incompatibles o versionar. Probar una partida anterior después de editar su configuración.
- **C04 · P2.** Las reglas de entero y texto se repiten en validación de defaults y valores. Centralizarlas. Validar primero la expresión regular y aplicar un límite de tiempo al evaluarla. Alinear la navegación `Validation` obligatoria en EF con la propiedad nullable y `ToValidation(null)`. Probar ida y vuelta de configuración sin reglas.
- **D01 · P2.** Mantener `SortMap`, desempate por id, `AsNoTracking`, escape de búsquedas y límite de 100 elementos. `ToPagedAsync` multiplica dos int sin controlar desbordamiento. Validar offset y devolver lista vacía para páginas posteriores al total. Probar fechas UTC, rango invertido, caracteres literales, orden desconocido y páginas con empates. El orden estable no congela datos entre peticiones concurrentes.
- **D02 · P2.** `MatchService.Index` carga participantes, usuarios, juego y configuraciones completos. `AsSplitQuery` evita multiplicación de filas, pero suma consultas. Medir conteo, tamaño de respuesta y latencia con salas pobladas antes de agregar índices. Evaluar una proyección de resumen para listados. En algunas respuestas de `Leave` falta `WithGame` y el mapper puede devolver `gameModule` vacío.
- **D03 · P2.** Las respuestas combinan texto, objetos con `error`, ValidationProblem y códigos de juego. Definir errores HTTP estables y documentar enums y nulabilidad. `ValidationFilter<T>` sigue adelante si falta el validador. Verificar en pruebas los registros esperados. El transformador OpenAPI agrega Bearer globalmente, incluso cuando hay operaciones anónimas. Comprobar el documento generado con `[AsParameters]` y publicar ejemplos del contrato SignalR aparte.

## Pruebas, operación y entrega

### T01 · P0 · Aislar la limpieza de las pruebas con PostgreSQL

[TestDb.DisposeAsync](tests/GameHub.Api.Tests/Infrastructure/TestDb.cs#L73) abre una conexión administrativa sin especificar la base temporal y filtra las sesiones con `current_database()`. Esa expresión corresponde a la conexión administrativa. **Puede interrumpir conexiones ajenas y dejar abierta la base que se quería borrar.** También limpia todos los pools del proceso y silencia excepciones de limpieza. La ejecución serial elegida en `TestInfrastructureConfig.cs` reduce interferencias entre clases, pero no protege otras aplicaciones.

Usar una instancia exclusiva y configurable para pruebas. Cerrar solo el origen de datos propio, verificar el nombre generado y limitar cualquier limpieza a esa base. Registrar los fallos y limpiar también cuando falla la migración durante la inicialización. Consolidar `TestDatabase` y `TestDb`. Comprobar con dos bases desechables que al destruir una la otra continúa operativa.

### T02 · P1 · Probar la integración que falta

Las clases `ConnectFourEngineTests` y `MatchLifecycleTests` prueban lógica local. `ConnectFourGameTests` y `GameActionPipelineTests` están bajo Unit, aunque crean bases, migran y leen con contextos nuevos. Conservar estas pruebas de persistencia y conflictos, identificarlas como integración y separar su ejecución en CI.

**Diferencia de entorno que falta verificar.** `TestDb.GetDataSource` usa `EnableDynamicJson()`. `DatabaseExtensions.AddDatabase` y la fábrica de diseño usan `UseNpgsql(connectionString)`. El tablero se mapea como `int[][]` en jsonb. Probar inicialización, jugada y lectura desde un contexto nuevo con la configuración real. La diferencia por sí sola no demuestra un fallo de serialización. Compartir la fábrica de configuración entre API y pruebas para evitar falsos positivos.

Las dependencias de pruebas incluyen MVC Testing y el cliente SignalR. `Program` ya es parcial. Aprovecharlos para iniciar un host de prueba con servicios aislados, autenticar clientes y ejercitar los endpoints y hubs reales. Los dobles del broadcaster siguen siendo útiles para verificar el orden de guardado y notificación.

### O01 · P0 de entrega · Publicación

El [Dockerfile](src/GameHub.Api/Dockerfile) ejecuta `dotnet publish -c Release`. El build local en esa configuración falló por la comprobación de licencia de ImageSharp. Determinar si existe una licencia aplicable al proyecto y suministrarla mediante configuración privada de build, o evaluar otra biblioteca compatible con los requisitos de procesamiento de avatares. No guardar claves en el repositorio. Verificar publicación limpia y construcción de la imagen. Validar por separado las etiquetas de SDK y runtime, ambas fijadas a `10.0.109`. No se comprobó su disponibilidad.

### O02–O05 · Entornos, persistencia y herramientas

- **O02 · P1 antes de desplegar.** Los archivos de configuración versionados contienen valores para JWT y conexiones. Compose selecciona Development y la semilla crea usuarios de demostración con credenciales fijas. Separar la configuración local de la desplegable, exigir valores externos en producción y reemplazar cualquier valor compartido que haya salido del entorno local. Restringir errores detallados de SignalR a desarrollo. Evitar copiar logs, artefactos locales y archivos de entorno al contexto de imagen con un `.dockerignore`.
- **O03 · P1 para bases existentes.** `Program` migra al arrancar incluso antes de resolver CLI. La semilla solo corre en desarrollo. Una base nueva fuera de desarrollo necesita aprovisionamiento de catálogo y administración. El SQL generado para [AddGameMatchParticipant](src/GameHub.Api/Migrations/20260826014442_AddGameMatchParticipant.cs) elimina cinco tablas anteriores y recrea el modelo. Importa si se actualiza desde antes de esa migración con datos. No implica que cada inicio borre tablas. Revisar copia de seguridad y migración de datos en ese caso. `AddMatchRevisionAndResult` deja revisión 0, causa nula y ganadores vacíos en filas anteriores. Decidir cómo mostrar finales históricos. Probar migración desde cero y desde una copia representativa antes de desplegar.
- **O04 · P2.** `CacheExtensions` conecta a Redis durante el registro, aunque no se encontraron consumidores funcionales de `ICacheService`. Puede condicionar el arranque incluso de la CLI. Diferir la conexión o hacer explícita su necesidad. `/health` responde una constante. Mantenerlo para comprobar proceso vivo y agregar disponibilidad de base y dependencias imprescindibles en una ruta separada. Medir errores de inicio, rechazos por código, conflictos de revisión y tiempo de recuperación sin registrar credenciales.
- **O05 · P2.** `CreateAdminCommand` y `ClearCacheCommand` simulan trabajo. El segundo informa éxito sin vaciar la caché. `CliExtensions` captura errores y puede terminar con código exitoso. Deshabilitar comandos incompletos o implementarlos con comprobación del efecto, scope propio y código de salida. `PlayConnectFourCommand` permite jugar en consola, pero convierte cero o negativos en la primera columna e imprime ganador incluso si hay empate. Probar estas entradas y evitar exigir infraestructura para ese modo local.

## Documentación y mantenimiento

| Fuente | Diferencia encontrada | Actualización útil |
|---|---|---|
| [readme.md](readme.md) | Plantilla con Courses, `src/MyApp.Api` y estructura anterior | Explicar GameHub, requisitos, arranque, puertos, datos de desarrollo, pruebas seguras y recorrido jugable |
| [AGENTS.md](AGENTS.md) | Señala que no hay tests y usa `Api/`. Omite el hub de juego y describe `roles` como claim | Reflejar `Presentation/Api`, el proyecto real de pruebas, ambos hubs y la política de códigos. Mantener las reglas de invitado y lista pública |
| [TODO.md](TODO.md) | El proyecto de pruebas ya existe. La contraseña custom ya es obligatoria. Los joins capturan `DbUpdateException` y contestan 409 | Conservar pendientes de paginado y Scalar. Sustituir los otros por pruebas de integridad, discriminación de errores, inicio acordado y coherencia entre rutas. Posponer imagen de catálogo, equipos y amistades |
| [TODO de Auth](src/GameHub.Api/Application/Auth/TODO.md) | Reconoce limpieza, login, límites y verificación de correo | Agregar política de sesiones, rotación concurrente y conservación del historial de invitados |
| [GameHub.Api.http](src/GameHub.Api/GameHub.Api.http) | Solo consulta `weatherforecast`, ruta inexistente | Agregar ejemplos ejecutables de anónimo, perfil, catálogo, creación e ingreso con variables locales |
| Comentarios de dominio | `MatchVisibility.Private` dice que no se lista. `MatchResult` y `Match.WinnerSeats` describen abandono sin ganadores aunque el servicio premia al rival | Alinear comentarios con contratos probados. Documentar identidad de dueño, columnas, asientos y eventos |

Otras tareas pequeñas que agruparía por módulo al tocarlo

- Revisar `CourseMappings` comentado, `ConnectFourService` vacío y el endpoint de ejemplo `admin-only`. Ubicar `UpdateUserRequest` en el namespace de DTOs. Normalizar namespaces y sufijos Async en cambios acotados.
- Revisar CS8604 de ingreso y búsqueda, CS9124 de captura doble de contexto en AuthService, CS8603 en pruebas y xUnit1051 por cancelación. Propagar `CancellationToken` desde endpoints de forma consistente.
- Coordinar versiones de paquetes entre ambos proyectos. La copia revisada ya incluye cambios locales en EF e Identity. Validar restauración, build y pruebas en un checkout limpio antes de atribuir los resultados al commit base.
- Capturar conflictos de restricciones conocidas por separado. Hoy algunas rutas convierten cualquier error de persistencia en conflicto y otras dejan que una restricción de borrado termine como error genérico. Registrar la causa interna y devolver un error estable al cliente.

## Plan de iteración y pruebas de salida

| Orden | Entrega acotada | Condición verificable |
|---|---|---|
| 1 | Aislar TestDb, separar pruebas y agregar una prueba de activación de hubs | Una ejecución deja intactas otras bases. La prueba detecta M02 antes de corregirlo |
| 2 | Corregir inyección de `IMatchBroadcaster` e inicio compartido por dueño y sala completa | Dos invitados crean e ingresan por id o invitación. El segundo inicia 4 en línea. Estado inicial disponible sin administrador |
| 3 | Asegurar participación, resultado y reconexión | Una partida llega a victoria, otra a empate y otra a abandono. El espectador se retira sin interrumpir. Dos clientes convergen tras reconectar |
| 4 | Unificar invitaciones, privacidad, sesión y registro | Las pruebas confirman quién ve el código, la contraseña obligatoria, la rotación única y la conservación de identidad al registrarse |
| 5 | Habilitar publicación verificable y actualizar guía de desarrollo | Release, imagen y arranque limpio correctos. Avatares recuperables. Un tercero puede repetir el recorrido documentado |

El trabajo de Release puede empezar desde la primera iteración. Dejar el segundo juego para después de comprobar qué abstracciones necesita realmente. No se estimaron horas ni cobertura porcentual sin una medición.

### Casos de aceptación del primer hito

1. **Dos invitados.** A crea una privada con asiento 2. B ingresa por código y obtiene asiento 1. B mueve primero independientemente del orden de llegada. Repetir la invitación no duplica participantes ni reinicia el tablero.
2. **Inicio simultáneo.** En un juego de prueba con mínimo 2 y máximo 3, solo el dueño puede iniciar manualmente con dos. Si coincide su solicitud con la tercera entrada, se confirma una sola inicialización. Si el inicio gana la carrera, el tercer jugador no entra a una partida en curso.
3. **Movimiento y persistencia.** La primera acción válida produce revisión 2. Una jugada inválida conserva revisión y tablero. Verificar el estado en un contexto nuevo. Dos escrituras en competencia producen como máximo una jugada válida sobre la misma revisión.
4. **Reconexión.** Desconectar a A, mover con B cuando le corresponda y reconectar a A. Debe recuperar asiento, tablero, revisión y turno. Probar también una reconexión posterior a la victoria sin depender de haber recibido `MatchEnded`.
5. **Salida y cierre.** En sala pendiente, transferir propiedad o cancelar y emitir el evento correspondiente. En juego, distinguir desconexión, salida de espectador y abandono explícito. Contrastar fecha final, causa, ganadores y ausencia de turnos activos.
6. **Identidad y privacidad.** Registrar al invitado durante la sesión y comprobar el mismo `sub` y las mismas partidas. Un tercero ve la privada en el listado sin recibir el código. Probar ingreso por contraseña correcta e incorrecta y que la búsqueda pública sea independiente del código.

### Decisiones que quedan abiertas

- ¿Cuánto tiempo se reserva un asiento tras una desconexión? Mientras se define, conservar el estado y distinguir el abandono explícito.
- ¿Un espectador puede compartir invitaciones? ¿Se quiere alguna excepción administrativa a la política de participantes? Aplicar por defecto la regla de AGENTS y acordar los permisos por tipo.
- ¿Cuándo expira o se regenera una invitación, especialmente al cambiar de dueño o contraseña?
- ¿Se quiere mostrar historial y resultado por HTTP además de SignalR? Hoy `MatchResponse` omite revisión, motivo y ganadores.
- ¿Existe una base con datos que deba conservarse entre versiones? Esta respuesta determina la estrategia de migración y limpieza de invitados.
