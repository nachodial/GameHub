# GameHub · Refinamiento de la primera entrega

**Estado del refinamiento** — Etapas 1, 2 y 3 implementadas. La sección 8 describe los motores y la recuperación. La sección 9 recoge criterios para cambios futuros.

El recorrido de referencia es 4 en línea 1 contra 1 con invitados. El [contrato para clientes](docs/partidas.md) incluye la sincronización y la recuperación.

Este documento consolida las respuestas del usuario. Para el alcance de esta entrega, las aclaraciones finales prevalecen sobre las propuestas de [RELEVAMIENTO.md](RELEVAMIENTO.md). En particular, **un fallo del motor conserva la plaza** y **al iniciar se invalida el enlace incluso para los miembros**.

## 1. Alcance y arquitectura acordados

| Decisión | Aplicación en la etapa 1 |
|---|---|
| Estructura | Monolito modular en el proyecto actual. EF Core directo y resultados tipados. Agregar dependencias solo por una necesidad concreta. |
| Dominio | Concentrar las transiciones e invariantes de partida en una única autoridad. Separar las reglas de participación de las de inicio y cierre. |
| Aplicación | Coordinar casos de uso, permisos, transacciones y resultados. Recibir identidad y datos explícitos en las operaciones refactorizadas. Evitar que dependan de `IResult`, `HttpContext` o `ClaimsPrincipal`. |
| Presentación e infraestructura | HTTP y SignalR traducen entradas y resultados. Infraestructura implementa persistencia y notificaciones. Integrar el flujo de jugadas existente con el cierre común. |
| Compatibilidad | Se admiten cambios incompatibles en HTTP y SignalR si mejoran el diseño. Documentar rutas retiradas, reemplazos, campos, errores y eventos afectados. |
| PostgreSQL | Los datos de desarrollo son descartables. Se puede rediseñar el esquema. Elegir entre migración incremental o nueva inicial según la complejidad y documentar la decisión y los pasos de actualización. |
| Límite | Acotar el cambio de capas al flujo de partidas. En Auth incluir el consumo y reemplazo atómicos del refresh token. Evitar una refactorización general de la API. |

## 2. Creación, identidad y plazas

- Solo partidas personalizadas con dueño. Un invitado puede crear y jugar. La identidad de juego sigue siendo `User.Id`, también al registrar una cuenta.
- Persistir por separado el origen de la partida, el usuario creador y el dueño actual. El origen y el creador sobreviven a la transferencia. El dueño debe ser jugador de esa misma partida. Al cancelar por falta de jugadores puede quedar sin dueño.
- Distinguir el identificador del participante del identificador de usuario al autorizar. Hoy `Match.OwnerId` apunta a `Participant.Id`.
- El creador ocupa la primera plaza de jugador. Puede elegir asiento, igual que quien ingresa. Si lo omite, el motor elige el asiento disponible. En 4 en línea elige el menor libre válido. Rechazar la elección ocupada o inválida sin sustituirla. En 4 en línea se requieren exactamente los asientos 1 y 2. Juega primero el 1, aunque haya ingresado después.
- Un usuario puede jugar en varias partidas simultáneas. Dentro de cada partida solo puede tener una participación. Mantener las restricciones únicas de usuario y asiento por partida.
- Excluir el ingreso de espectadores en esta entrega, incluso por invitación. Si el modelo conserva ese tipo, un espectador carece de asiento, no suma al cupo, no hereda la propiedad y su salida nunca implica rendición.
- Admitir `Public` y `Private`. Rechazar `FriendsOnly` en la creación. Exigir juego visible y motor interno disponible. Ocultar el juego posteriormente no interrumpe salas existentes.
- El dueño puede crear, iniciar, salir y cancelar según el estado. Los datos elegidos al crear quedan fijos. No habilitar edición de visibilidad, contraseña, configuración, asientos ni participantes por el dueño.

## 3. Ciclo de vida y participación

| Estado | Intención | Regla y efecto |
|---|---|---|
| `Pending` | Ingresar | Validar acceso, pertenencia, cupo y asiento. Incorporar al jugador antes de evaluar el inicio automático. |
| `Pending` | Iniciar manualmente | Solo el dueño cuando se alcanza el mínimo. Si el máximo es nulo, el inicio es exclusivamente manual. |
| `Pending` | Completar el máximo finito | Iniciar automáticamente por la misma operación de dominio en todas las vías habilitadas, incluso si se llena al crear. En 4 en línea inicia el segundo ingreso. |
| `Pending` | Salir | Quitar al participante. Si sale el dueño, transferir al jugador restante que ingresó primero. Si no queda ningún jugador, cancelar. |
| `Pending` | Cancelar explícitamente | Dueño o administrador. Cerrar sin ganador. |
| `Started` | Ingresar | Rechazar jugadores nuevos. Los miembros pueden recuperar la partida por id. |
| `Started` | Jugar | Validar jugador, asiento, turno y acción. Guardar tablero, revisión y eventual resultado juntos. |
| `Started` | Salir como jugador | Registrar `Participant.AbandonedAt` y conservar el asiento histórico. El motor decide si sigue la partida. En 4 en línea finaliza por `Abandoned` y gana el rival. |
| `Started` | Cancelar | Solo administrador. Cerrar sin ganador. El dueño que sale como jugador abandona. |
| `Pending` o `Started` | Perder conexión o cerrar la última pestaña | En la etapa 1 se conservaba la plaza indefinidamente. Desde la etapa 3 rigen los plazos de la sección 8. |
| `Finished` o `Canceled` | Repetir operaciones | Estados terminales. Nunca reabrir, duplicar el cierre ni sobrescribir un resultado confirmado. |

**Salida única.** El servidor aplica el estado vigente cuando procesa la operación. Si el inicio se confirma antes que una salida enviada desde el lobby, la salida cuenta como abandono. Si la salida se confirma primero, el inicio debe revalidar los jugadores presentes. Documentar esta consecuencia para el cliente.

**Inicio exitoso.** Validar la partida aún pendiente, crear una sola instancia, pasar a `Started` y fijar la revisión de juego en 1. En 4 en línea el tablero comienza vacío y el asiento 1 está activo. Un segundo inicio autorizado devuelve el estado ya iniciado sin repetir efectos.

**Fallo de inicialización del motor.** Confirmar el ingreso y la plaza, conservar `Pending` y comunicar el error únicamente en la respuesta HTTP del intento fallido y en el evento de sala `MatchStartFailed`. No persistirlo en la partida. El dueño reintenta mediante la misma operación de inicio. No dejar tablero parcial, incrementar revisión de juego ni anunciar `MatchStarted`. Un ingreso repetido no dispara el reintento. Distinguir este caso de un fallo de persistencia que impida confirmar la plaza.

**Finalización.** Victoria, empate y abandonos que terminan la partida pasan por la misma lógica de cierre. Registrar fecha, motivo y ganadores según corresponda. La cancelación se distingue del resultado competitivo. Al terminar no quedan turnos activos, aunque se conserven los asientos históricos.

## 4. API, permisos e invitaciones

### Superficie de escritura

| Operación actual | Decisión |
|---|---|
| `POST /api/matches/custom` | Conservar como única creación. |
| Ingreso por id, ingreso por código y salida | Conservar los tres casos de uso. Compartir reglas de ingreso y aplicar la salida única. |
| Inicio y cancelación | Exponer operaciones explícitas con los permisos de la sección 3. |
| `POST /api/matches`, `PUT`, `PATCH` y `DELETE` administrativos de partida | Retirar. El admin puede cancelar mediante la operación específica. |
| Escrituras directas de `/api/participants` y `/api/match-configurations` | Retirar altas, reemplazos, modificaciones y bajas. Mantener consultas con sus permisos. |
| Consultas de partidas | Conservar listado y detalle, respetando la visibilidad de los datos. |

Un administrador que participa tiene los mismos derechos de jugador o dueño que los demás. Su rol administrativo por sí solo no habilita inicio, acceso al código ni edición.

### Acceso y reingreso

- Las privadas siguen listadas públicamente para los usuarios autenticados. El ingreso nuevo por id exige contraseña válida en las privadas. El código vigente permite entrar sin contraseña.
- El backend genera un código único para cada sala personalizada pendiente. **Solo el dueño actual puede verlo**. Excluirlo de búsquedas públicas, conteos dependientes del secreto y respuestas a terceros, incluidos otros jugadores y administradores ajenos.
- Al transferir propiedad, invalidar el código anterior y generar otro para el sucesor. Al iniciar, invalidar el enlace para todos. Una sala cancelada tampoco admite ingresos.
- Mientras el código esté vigente, repetir el ingreso por código o por id como miembro devuelve la partida sin duplicar al usuario, cambiar su asiento ni repetir el inicio. **Desde el inicio solo se vuelve por id.** Esta aclaración sustituye la respuesta inicial sobre reingreso por enlace tras empezar.
- El detalle HTTP para usuarios autenticados ajenos incluye datos de sala, jugadores, estado y resultado final. Reservar tablero y revisión de juego a los participantes. El detalle omite los errores de inicio.

## 5. Concurrencia, persistencia y notificaciones

1. Usar un bloqueo transaccional breve por partida en PostgreSQL para cambios de sala e inicio. Resolver según el orden de confirmación. Revalidar los datos bajo el bloqueo, incluidos código, propiedad, cupo y asiento cuando correspondan.
2. Si dos ingresos compiten, pedir al motor el siguiente asiento disponible solo si el solicitante no eligió uno. Respetar el asiento explícito o rechazar el ingreso.
3. Asegurar que la creación con dueño, la transferencia y los cambios de sala se confirmen completos. Si el inicio tiene éxito, confirmar juntos la última plaza, la instancia, el estado y la revisión. Respetar la excepción de fallo del motor de la sección 3.
4. Usar concurrencia optimista para jugadas. Mantener la revisión de juego independiente de los cambios de sala. Una acción válida incrementa una vez la revisión, incluida una jugada ganadora. Un rechazo no modifica tablero ni revisión.
5. Registrar cada abandono una sola vez por participante. Si el juego sigue, incrementar la revisión y bloquear nuevas jugadas de quien abandonó. Coordinar jugada, abandono y cancelación para que solo prevalezca un cierre. En conflicto, descartar cambios locales fallidos y volver a evaluar sobre datos confirmados. No deducir éxito de una entidad modificada en memoria.
6. Corregir la activación de `MatchHub` usando el registro existente de `IMatchBroadcaster`. Integrar fin normal, abandono y cancelación con el ciclo común. Emitir los eventos actuales correspondientes **después de confirmar**. Una transacción revertida no publica efectos y una operación repetida no duplica eventos.
7. Probar el flujo actual en los servicios y adaptadores. La etapa 3 agregó el protocolo de recuperación y las pruebas con clientes HTTP y SignalR reales.

## 6. Auth · Excepción incluida en la etapa 1

El consumo del refresh token vigente y la persistencia de su reemplazo forman una transacción. Emitir la nueva cookie después de confirmar. Con dos solicitudes que presentan la misma cookie, **una sola rota el token**. La otra devuelve **401** sin borrar ni sobrescribir la cookie nueva y sin revocar la sesión ganadora.

Cubrir token vencido o revocado, fallo al guardar el reemplazo y la interacción con logout, que hoy comparte la operación de consumo. Mantener la identidad del invitado al registrar una cuenta. El resto del rediseño de sesiones queda fuera de alcance.

## 7. Criterios de aceptación de la etapa 1

La etapa 1 se verificó con pruebas unitarias y PostgreSQL. La siguiente tabla agrupa los criterios originales por cobertura. La etapa 3 agregó las [pruebas con clientes reales](tests/GameHub.Api.Tests/Integration/RealtimeTests.cs). La publicación Release y la imagen Docker se verifican por separado.

| Área | Comprobaciones |
|---|---|
| Aislamiento | [TestDb](tests/GameHub.Api.Tests/Infrastructure/TestDb.cs) crea y migra bases descartables. La limpieza de una base conserva las conexiones de la otra. |
| Admisión | [MatchFlowTests](tests/GameHub.Api.Tests/Integration/MatchFlowTests.cs) cubre privadas, ingreso por código o contraseña, asientos, permisos, reingreso y caducidad de la invitación. |
| Inicio y concurrencia | Inicio manual y automático, límites de jugadores, fallo de inicialización con plaza conservada, reintento y competencia entre ingresos, inicio, salida y cancelación. |
| Propiedad y cierre | Sucesión, rotación del código, cancelación de salas vacías, revisión y resultado ante jugadas, abandonos y cierres concurrentes. |
| Sesión | [RefreshTokenTests](tests/GameHub.Api.Tests/Integration/RefreshTokenTests.cs) cubre rotación concurrente, vencimiento, reversión ante fallo, logout e identidad del invitado al registrarse. |
| Contrato | [Partidas](docs/partidas.md) detalla operaciones, permisos, eventos, cambios incompatibles y migraciones. |

## 8. Motores y sincronización

### Etapa 2 · Contrato de motores y configuración

**Decisión confirmada** — Fijar módulo, versión de catálogo, versión de motor y valores efectivos, incluidos los predeterminados, **al crear la sala**. Los cambios de catálogo solo afectarán a salas nuevas, incluso si una sala anterior sigue esperando jugadores.

**Decisiones de la etapa 2**

- `Game.Version` identifica la revisión de catálogo y se conserva en `Match.GameVersion`. El par `(GameModule, EngineVersion)` identifica las reglas ejecutables. Varias revisiones del catálogo pueden compartir un motor. Los rebalanceos y las configuraciones opcionales compatibles permiten conservar la versión del motor. Si una opción nueva falta en una partida anterior, el motor debe mantener el comportamiento previo. El catálogo puede contener juegos visibles sin motor disponible. Al crear la sala se exige un motor interno compatible con los cupos y las configuraciones efectivas.
- Conservar en la API las implementaciones necesarias para las partidas anteriores. Si falta la versión exacta, informar el error y dejar intacta la partida. Esta situación se distingue de una excepción al inicializar un motor disponible, que conserva la plaza según la sección 3.
- El catálogo propone mínimo y máximo de jugadores. El motor valida los límites, elige el asiento automático, verifica los solicitados y comprueba la composición antes de iniciar. El cupo limita la cantidad de jugadores. Los identificadores de asiento pueden ser positivos y no consecutivos. La partida garantiza cupo, pertenencia y unicidad.
- El adaptador del juego conserva el acceso a EF Core. Cada motor decide turnos, acciones, resultados y consecuencias de abandono. La aplicación gestiona transacciones, revisiones y notificaciones.
- Los juegos solo admiten configuraciones de ámbito `Match`. Para cada una se valida el valor enviado o, en su ausencia, el predeterminado. Si faltan ambos, se rechaza una obligatoria y se omite una opcional. Un valor explícito inválido siempre se rechaza. El motor puede validar combinaciones antes del primer guardado.
- Conservar módulo, ambas versiones, cupos, duración y valores efectivos. Para cada valor guardar identificadores de origen, nombre técnico, etiqueta, tipo y orden. En `Select` conservar el ID como texto y guardar además nombre técnico y etiqueta de la opción elegida. Editar o desvincular configuraciones solo afecta a salas nuevas.
- La etapa 2 dejó los plazos de desconexión para la etapa 3. Equipos, otros juegos y ejecución externa siguen fuera del alcance. El [contrato y las notas de migración](docs/partidas.md) describen el comportamiento de la API.

### Etapa 3 · Sincronización y recuperación

**Decisiones de la etapa 3** — Una instancia de API, dos hubs y estado completo por revisión recuperable desde PostgreSQL. Los avisos son transitorios. Quedan fuera la distribución entre instancias, la entrega durable y el vencimiento por duración máxima de la partida.

#### Plazos de desconexión

- Contar por jugador y partida. En espera vale cualquier suscripción a esa sala en `/hubs/realtime`. En juego solo cuenta una conexión a ese tablero en `/hubs/game`. Otra pestaña o dispositivo del mismo usuario puede mantener la presencia. Avisar la desconexión y el regreso sin publicar el plazo.
- En espera reservar la plaza **2 minutos** desde la creación, el ingreso o la pérdida de la última suscripción. Pasado ese mínimo, la plaza sigue ocupada hasta que se procesa la salida. Si el jugador vuelve antes, conserva su lugar. Si el juego comienza antes, recibe el plazo completo de juego. Al retirar la plaza se aplica la sucesión, rotación de código o cancelación habitual.
- Al iniciar dar a todos **60 segundos** para abrir el tablero. Al perder la última conexión al juego vuelve a correr ese plazo. Se puede seguir jugando durante la espera. Desde el instante del vencimiento se rechaza la reconexión al tablero en curso, aunque el proceso periódico aún no haya actuado. El motor decide las consecuencias de un abandono individual.
- Si todos están desconectados en juego, esperar hasta el último vencimiento y cancelar sin ganador si nadie vuelve. Quien agotó su plazo ya no puede retomar. Si alguien vuelve a tiempo se respetan los plazos originales de los demás.
- El proceso revisa las partidas cada **10 segundos**. El intervalo y ambos plazos son configurables. Los vencimientos se guardan en memoria. Al reiniciar la API se da un plazo completo a cada jugador de sala pendiente o partida en curso. Una salida explícita sigue siendo inmediata.

#### Sincronización y permisos

- Al salir de una sala o abandonar una partida que continúa, retirar al usuario de ambos grupos en todas sus pestañas. El jugador que abandonó conserva el detalle público y recupera acceso al tablero cuando termina la partida.
- Si se cancela una partida iniciada, conservar el último tablero en modo lectura, sin turnos ni ganadores. Una sala cancelada antes de iniciar carece de tablero.
- Exigir la revisión vista por el jugador en `SendAction`. Ante conflicto, rechazar y enviar el estado vigente solo a esa conexión. Recuperar una lectura coherente de tablero, revisión, turnos y resultado. Ignorar revisiones antiguas y evitar repetir jugadas de resultado desconocido.
- Verificar con clientes HTTP y SignalR reales y PostgreSQL el recorrido de dos invitados hasta victoria, reconexión después de una jugada y tras el cierre, empate, abandono, cancelación, conflictos, permisos, varias pestañas y vencimientos.

## 9. Criterios para el modelado futuro

Estas decisiones orientan el diseño posterior. El contrato vigente se describe en [Partidas](docs/partidas.md).

| Concepto | Estado actual | Criterio futuro |
|---|---|---|
| Duración | Se copia `Game.MaxDuration` al crear la sala. El valor no dispara ningún cierre. | Descartar el límite global como regla de plataforma. Evaluar más adelante una duración opcional por partida o un cierre por inactividad. |
| Turno e inactividad | El plazo de desconexión solo mide ausencia de conexión. | El juego y su configuración determinarán si hay límite para pensar. Una partida de ajedrez podría admitir un minuto por turno o tiempo libre. |
| Creador y dueño | `CreatorUserId` conserva el origen. En espera se transfiere `OwnerId`. En juego, registrar un abandono no transfiere la propiedad. | Conservar al creador como dato histórico. Si la partida continúa, solo importa el dueño vigente. Queda por definir la sucesión cuando abandona durante el juego. |
| Acciones | Se recupera el estado completo por revisión. | Cada motor decidirá si necesita conservar acciones individuales. |
| Abandono | La salida explícita en juego y el vencimiento individual pasan por el mismo flujo y registran `AbandonedAt`. | Distinguir la causa voluntaria de la desconexión para poder aplicar penalizaciones diferentes. No hay penalizaciones definidas. |
| Catálogo | Es el conjunto de juegos publicados y sus definiciones administrables, como cupos y configuraciones. `Game.Version` identifica la revisión declarada. Los cambios de definición no la incrementan automáticamente. | La orientación inicial es aumentar la versión ante cambios significativos. Falta precisar qué se considera menor y cómo se incrementa. `EngineVersion` identifica la compatibilidad de las reglas ejecutables. |

Los [pendientes de revisión](TODO.md) se mantienen separados de los hallazgos históricos del [relevamiento](RELEVAMIENTO.md).
