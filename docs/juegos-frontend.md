# De la sala al juego en ClientGameHub

Guía de implementación para el cliente Vue 3 y TypeScript. Las rutas que empiezan con `src/features`, `src/app` y `src/shared` pertenecen a ClientGameHub. El [contrato de partidas](partidas.md) y las [decisiones de diseño](decisiones.md) describen el comportamiento de la API.

## Alcance acordado

El primer entregable es **4 en línea jugable de punta a punta**. Cada juego concentra sus componentes, layouts, recursos, tipos y acciones en su propia carpeta. La [guía para sumar otro juego](#cómo-incorporar-otro-juego) describe cómo extender la solución.

| Decisión | Comportamiento |
|---|---|
| Inicio manual o automático | Al confirmarse el inicio, pasar de `/matches/:matchId` a `/matches/:matchId/play` sin pedir otro clic. |
| Vista inmersiva | Ocultar la navegación habitual de GameHub. Cada juego organiza el espacio disponible. |
| Catálogo | Mantener la ficha, los íconos y las pestañas actuales. La modularización abarca solo la experiencia jugable. |
| Navegación durante el juego | Advertir antes de salir, desconectar si se confirma y permitir retomar dentro del plazo del servidor. Abandonar es una acción explícita diferente. |

El resto del documento propone cómo implementar estas decisiones con el código actual.

## Qué significa crear la instancia

Hay dos momentos distintos en el recorrido de una partida.

1. **El servidor inicia la partida una vez.** [MatchLifecycleService](../src/GameHub.Api/Application/Matches/Services/MatchLifecycleService.cs) resuelve el motor por `(gameModule, engineVersion)`, valida los asientos y llama a `InitializeAsync`. En [4 en línea](../src/GameHub.Api/Application/GameEngines/ConnectFour/ConnectFourGame.cs) esto crea el tablero persistente asociado a la partida. La API confirma la instancia y el estado `Started` en revisión 1 antes de avisar a la sala.
2. **Cada cliente monta una vista de esa instancia.** Al entrar, recargar o volver desde otro dispositivo, el cliente obtiene el detalle, abre el hub si tiene acceso y muestra el estado completo que recibe. La vista conserva únicamente estado de presentación, por ejemplo el foco de teclado. Volver a la partida nunca implica invocar `start` ni crear un tablero vacío.

El cliente ya tiene `matchesApi.start`, `useMatchLobby`, `useMatchState` y `MatchHubClient.sendAction`. Hoy `MatchWaitingPage.vue` muestra el turno y el aviso «Todavía no podés jugar desde acá». Falta conectar la vista del juego con el estado recibido y exponer el envío de jugadas a través de la misma sesión. Se conserva el transporte del ADR-001 de ClientGameHub. Este recorrido se puede implementar con la API existente.

## Cómo separar los juegos

Propuesta de organización dentro de ClientGameHub. La ruta pertenece a `matches`. Cada módulo ofrece una entrada pública y mantiene sus detalles de implementación dentro de su carpeta.

```text
src/
  app/layouts/
    PlayLayout.vue                 Contenedor inmersivo sin navegación
  features/
    games/                         Catálogo y ficha existentes, sin cambios
    matches/
      routes.ts                    Sala y juego
      pages/
        MatchWaitingPage.vue       Sala y detalle sin acceso al tablero
        MatchPlayPage.vue          Sesión de juego y tablero final
      components/
        GameHost.vue               Carga del módulo y enlace con la sesión
        MatchControls.vue          Acciones comunes y confirmaciones
      composables/
        useMatchDetail.ts          Identidad, detalle HTTP y acceso
        useMatchLobby.ts
        useMatchState.ts
  game-modules/
    contracts.ts                   Datos y acciones que cruzan el límite
    registry.ts                    Entradas públicas disponibles
    connect-four/
      index.ts                     Versiones soportadas y carga diferida
      ConnectFourGame.vue          Adaptación de datos y eventos
      layouts/ConnectFourLayout.vue
      components/Board.vue
      components/Disc.vue
      assets/
      state.ts                     Esquema y tipos del estado
      actions.ts                   Acciones y mensajes de rechazo
      __tests__/
  shared/
    lib/realtime/                  Transporte y contrato genérico del hub
    ui/                            Botones, diálogos, avatares y otros primitivos
```

- **La plataforma** conoce partidas, participantes, permisos y conexión. `GameHost` resuelve la entrada, entrega datos y recibe acciones. La confirmación de abandono, la cancelación y la recuperación de conexión se implementan una vez en `matches`.
- **El juego** interpreta su estado, decide la disposición de la pantalla, representa sus piezas y construye sus acciones. Puede usar los primitivos de `shared`. Sus componentes internos no dependen de la ruta, del cliente HTTP, del hub ni de otro juego.
- **Los recursos** exclusivos se importan desde el módulo con rutas relativas. Usar estilos locales y clases acotadas al juego. Reservar `src/assets` y `public` para recursos globales. Al implementar, actualizar la convención de recursos de `ClientGameHub/AGENTS.md` para reflejar esta excepción.
- **La reutilización** se decide por responsabilidad. Un botón pertenece a `shared`, un control que conoce el abandono pertenece a `matches` y una ficha roja pertenece a `connect-four`. Evitar un tablero universal y registros de juegos dentro de `shared`.

### Registro y compatibilidad

Resolver con la pareja exacta guardada en `MatchDto`. Por ejemplo, una partida con `gameModule = "connect-four"`, `gameVersion = 5` y `engineVersion = 1` debe abrir la vista compatible con el motor 1. `gameId` sirve para consultar el catálogo y `revision` para ordenar estados de una partida.

Usar un registro explícito con carga diferida. Cada entrada declara las versiones que entiende. El registro solo importa las entradas públicas y rechaza claves duplicadas. Los nombres recibidos por HTTP sirven para buscar en el registro, nunca para construir rutas de importación.

```ts
// src/game-modules/connect-four/index.ts
export const connectFour = {
  gameModule: 'connect-four',
  versions: new Map([[1, () => import('./ConnectFourGame.vue')]]),
}
```

En `GameHost`, buscar `registry.get(match.gameModule)?.versions.get(match.engineVersion)`, esperar el cargador y montar su exportación predeterminada mediante `<component :is="…">`. Mantener el componente en un `shallowRef`. Usar una clave estable por partida, usuario, módulo y versión. Las revisiones nuevas actualizan las propiedades de la vista sin remontarla.

Si la clave no existe, mostrar «Esta versión del juego no está disponible» y permitir actualizar el cliente. Si falló la descarga, permitir reintentarla. Conservar el acceso a la salida y al resultado disponible. No intentar otra versión del juego. Diferenciar este fallo local del rechazo `core.game_unavailable` del servidor.

Conservar `features/games/lib/presentation.ts` y `features/games/lib/sections.ts` sin cambios. Que el catálogo muestre un juego como ajedrez no implica que exista una versión jugable en el registro.

### Contrato entre la sesión y el módulo

El siguiente ejemplo usa tipos que ya existen en el cliente. `GameInput` es una propiedad de solo lectura del componente de entrada. Se construye a partir del detalle y del último estado confirmado. El anfitrión entrega únicamente los datos necesarios para jugar.

```ts
import type { MatchConfigurationDto, MatchParticipantDto } from '@/features/matches/types'
import type { StateUpdated } from '@/shared/lib/realtime/matchHubClient'
import type { JsonValue } from '@/shared/lib/realtime/signalRConnection'

export type GameAction = { type: string; payload: JsonValue }

export type GameInput = {
  snapshot: Readonly<StateUpdated<JsonValue>>
  participants: readonly MatchParticipantDto[]
  configurations: readonly MatchConfigurationDto[]
  mySeat: number
  canAct: boolean
  sending: boolean
  rejectionCode: string | null
  send: (action: GameAction) => Promise<void>
}
```

Crear `send` vinculado a la sesión y la revisión que se le entregó a la vista. Antes de enviar, verificar que ambas sigan vigentes. Así una selección demorada no toma por accidente una revisión más reciente. El módulo recibe los rechazos específicos mediante un código que traduce localmente. El anfitrión maneja los errores `core.*`.

El componente de entrada valida `snapshot.state` con el esquema de su versión antes de ofrecer controles. Puede usar Zod, ya instalado. Los componentes internos reciben el estado tipado y emiten intenciones como elegir una columna. Los cambios visuales transitorios viven en Vue. El último tablero confirmado vive en `useMatchState`.

## De la sala a la vista inmersiva

### Rutas y layouts

Conservar `MatchWaiting` y agregar `MatchPlay` en `src/features/matches/routes.ts`. Reutilizar la sesión de invitado o cuenta que resuelve el router. El juego admite invitados.

```ts
// Nueva entrada de matchesRoutes
import type { RouteRecordRaw } from 'vue-router'

const matchPlay: RouteRecordRaw = {
  path: '/matches/:matchId(\\d+)/play',
  name: 'MatchPlay',
  component: () => import('./pages/MatchPlayPage.vue'),
  meta: { title: 'Partida', layout: 'play' },
}
```

1. Añadir `play` a `LayoutName` e `isLayoutName` en `src/shared/types/layout.ts`. Registrar `PlayLayout.vue` en `src/app/layouts/index.ts`. `App.vue` ya resuelve el layout por `meta.layout` y mantiene la conexión general fuera de la vista.
2. En `PlayLayout`, ofrecer un `main` con la altura disponible, márgenes seguros en móvil y un slot. Omitir `AppHeader`, las migas de pan y el ancho máximo de `DefaultLayout`. La inmersión funciona en el navegador sin solicitar pantalla completa al sistema.
3. En `MatchPlayPage`, montar `GameHost` y ofrecerle los controles comunes mediante un slot que se transmite al layout de cada juego. Incluir una forma visible de salir, la acción de abandono mientras se juega, la cancelación si corresponde y acceso a la apariencia. Si el módulo tarda o falla, la página conserva los controles y muestra la recuperación.
4. En `ConnectFourLayout`, dar prioridad al tablero. En escritorio, ubicar jugadores y turno junto al tablero. En móvil, compactarlos encima de las columnas. Conservar controles accesibles sin depender de pasar el puntero. La ubicación de las fichas, los temas de tablero y los estilos específicos quedan dentro de `connect-four`.

### Elegir el destino sin duplicar sesiones

Extraer de `MatchWaitingPage` la carga del detalle, la identidad del participante y el cálculo de `boardId` a `useMatchDetail`. Usar esa misma regla para elegir el destino en ambas páginas. Solo `MatchPlayPage` llama a `useMatchState`. Quitar de la sala la conexión de juego y el aviso provisional. El cambio de layout desmonta la página anterior.

| Origen | Acción |
|---|---|
| `MatchesList` al crear o ingresar | Elegir `MatchWaiting` o `MatchPlay` con el DTO recibido y navegar con `push`. Si ya comenzó y hay acceso, ir directo al juego. |
| `JoinMatchPage` al ingresar por código | Aplicar la misma regla con `replace`. Sacar el código de la URL y pasar solo `match.id` como `matchId`. |
| `MatchWaitingPage` al confirmar inicio o abrir un enlace antiguo | Usar `router.replace({ name: 'MatchPlay', params: { matchId: match.id } })` si hay acceso al tablero. Así «Atrás» no devuelve a una sala que redirige otra vez al juego. |
| Listado de partidas en `MatchesTable` | Usar «Ir a la sala», «Retomar partida», «Ver resultado» o «Ver detalle» según fase y acceso. Resolver otra vez al abrir, porque el listado puede estar atrasado. |
| Enlace directo o recarga de `/play` | Leer `matchesApi.show(matchId)` al entrar, sin depender de datos de navegación. Si está pendiente o solo corresponde ver el detalle, usar `replace` hacia `MatchWaiting`. Con 404 mostrar partida inexistente. Ante error temporal ofrecer reintento en la misma ruta. |

Esperar a que se resuelvan identidad y detalle antes de redirigir. Comparar el destino con la ruta vigente y descartar respuestas tardías. Si el hub corta la conexión y HTTP aún indica acceso, mostrar recuperación en `/play` mientras se actualiza el detalle. Esto evita un ciclo de redirecciones, por ejemplo entre el vencimiento del plazo y la limpieza del servidor.

### Inicio y primer estado

1. En creación, ingreso por id o invitación, consumir `startErrorCode` en la respuesta porque las consultas posteriores ya no lo traen. El detalle de la partida permite resolver el juego aunque el catálogo lo haya ocultado.
2. En `Pending`, conservar `useMatchLobby`. Un jugador se suscribe con `JoinMatchGroup` y vuelve a leer el detalle al suscribirse, al reconectar y ante `MatchUpdated`, `MatchStarted` o `MatchCanceled`. Así se cubre un inicio ocurrido entre la primera lectura y la suscripción.
3. El dueño puede pulsar «Iniciar partida» desde el mínimo. Bloquear el botón durante `matchesApi.start(id)`. Al completar el máximo finito, la API inicia automáticamente. En 4 en línea el segundo ingreso ya puede devolver `Started`. Quien entra en ese momento debe poder jugar aunque jamás haya recibido `MatchStarted`.
4. Si falla la inicialización, la sala queda en espera con las plazas confirmadas. Mostrar el aviso de `startErrorCode` o `MatchStartFailed` una sola vez por intento. Permitir que el dueño reintente. Evitar un bucle de inicio automático desde el cliente.
5. Con `Started` confirmado, pasar a `/play`. Al desmontar la sala, `useMatchLobby` deja el grupo y conserva la conexión general. En la vista de juego, registrar los manejadores de `useMatchState` antes de conectar a `/hubs/game?matchId=…`. Abrir el hub en paralelo con la carga del módulo. El plazo de presencia ya está corriendo. El primer `StateUpdated` puede llegar antes de que termine la descarga del componente.

### Acceso al tablero

Conservar la comprobación de `boardId` de la página actual. Identificar al jugador por `participant.userId` y `type`. Para la propiedad de la sala comparar `ownerId` con `participant.id`. Para el turno usar `participant.seat`. Los asientos pueden ser discontinuos.

| Situación | Qué mostrar | Hub de juego |
|---|---|---|
| En espera o cancelada antes de empezar | Sala o resumen de cancelación | Cerrado |
| En curso, jugador sin abandono con revisión visible | Juego al recibir estado válido | Abierto |
| En curso, jugador que abandonó | Detalle con aviso de abandono | Cerrado |
| Finalizada o cancelada con revisión positiva, participante con acceso | Último tablero en modo lectura, incluso si abandonó | Abierto para recuperar el estado |
| Sin participación o con revisión oculta | Solo detalle autorizado, incluso para un administrador | Cerrado |

Un administrador conserva la acción de cancelar en curso aunque no pueda ver el tablero. La API vuelve a verificar los permisos en cada conexión.

### Salir de la vista, retomar y abandonar

- **Navegar** a otra página o partida durante el juego requiere un aviso. Usar `onBeforeRouteLeave` y `onBeforeRouteUpdate` cuando cambie el id. Proponer «Si salís, te desconectás de la partida. Volvé pronto para no perder tu lugar», con «Seguir jugando» y «Salir de la vista». Si se cancela, conservar vista y conexión. Al confirmar, limpiar la sesión cuando la navegación se concrete. Recargar, cerrar una pestaña o navegar nunca ejecuta `leave`. La confirmación personalizada se limita a la navegación interna.
- **Desconectarse** inicia el plazo al perder la última conexión válida. Por defecto son 60 segundos estrictos en juego. Otra pestaña conectada al mismo tablero conserva la presencia. Evitar una cuenta regresiva local porque el servidor controla el vencimiento.
- **Abandonar** requiere una confirmación propia y llama a `matchesApi.leave(id)`. En 4 en línea gana el rival. Actualizar el detalle según la respuesta, sin pedir una segunda confirmación de navegación tras abandonar. En espera, salir libera el asiento si la sala sigue pendiente cuando la API procesa la solicitud.
- **Retomar** desde el listado o el enlace `/play` abre una conexión nueva con la misma identidad. Esperar el estado vigente antes de habilitar controles. Si la partida cerró, mostrar el último tablero en la misma ruta para quienes tengan acceso. Permitir volver a la lista de partidas sin advertencia al finalizar o cancelar.

El listado actual empieza filtrado por partidas públicas en espera. Para que «Salir de la vista» deje un camino de regreso, proponer que lleve a `/matches` con un enlace «Retomar partida» al id de origen. Conservar ese id en el estado de navegación, consultar el detalle para verificar la identidad, el acceso y la fase, y actualizar el enlace a «Ver resultado» si ya terminó. Evitar conservar una conexión de juego oculta. Si el jugador eligió otro destino mediante el navegador, respetar ese destino.

## Envío de jugadas y recuperación

Ampliar `src/features/matches/composables/useMatchState.ts`. Mantener allí la única referencia al `MatchHubClient` de esa partida e identidad, el último estado completo, la sincronización, la acción pendiente y los temporizadores. Los componentes del juego nunca invocan SignalR directamente.

1. **Habilitar la interacción.** Comprobar identidad, acceso, partida en curso, conexión activa, estado validado y sincronizado, asiento propio incluido en `activeSeats` y ausencia de otra acción pendiente. El módulo puede restringir más las acciones, por ejemplo al elegir una columna llena. No asumir que siempre hay un único asiento activo.
2. **Enviar.** Comprobar otra vez esas condiciones y que la revisión sobre la que se decidió la acción siga vigente. Marcar la acción como pendiente antes del primer `await`. Llamar a `hub.sendAction(action.type, action.payload, expectedRevision)`. El servidor determina la identidad y el asiento.
3. **Confirmar.** Una invocación resuelta solo indica que terminó el método. La API también retorna normalmente al rechazar una jugada. Mostrar el cambio cuando llegue `StateUpdated`. Una revisión superior sustituye el estado completo y deja sin efecto la acción local anterior, incluso si el cambio vino de otra pestaña. Nunca aplicar la jugada dos veces.
4. **Recuperar.** Si se corta el transporte o vence la espera sin confirmación, bloquear nuevas jugadas. Al reconectar esperar el estado inicial. Si falta, usar `requestSnapshot()` con un intento acotado y después ofrecer «Reintentar conexión». Recuperar el estado antes de liberar la acción incierta. Nunca reenviarla automáticamente.

| Señal | Respuesta del cliente |
|---|---|
| Revisión menor que la última aplicada | Descartar el mensaje. |
| Revisión igual | Evitar animaciones y avisos repetidos. Permitir que confirme la sincronización tras reconexión o recuperación. Un duplicado ordinario no libera una jugada pendiente. |
| Revisión mayor, incluso con saltos | Aplicar el estado completo. Si el detalle HTTP muestra una revisión más nueva, bloquear jugadas y recuperar el tablero. Una lectura HTTP atrasada nunca reabre una partida cerrada. |
| `core.conflict` | Bloquear y esperar el estado que la API envía a continuación. Si falta, pedirlo. |
| Rechazo propio del juego | Liberar la acción y mostrar la explicación del módulo. Conservar el tablero confirmado. Hoy el manejo genérico de `ActionRejected` marca la sesión como desincronizada incluso para estos rechazos. Separar ambos casos. |
| Pérdida de permiso, abandono o partida cerrada | Bloquear, releer el detalle y recalcular el acceso. Descartar el tablero si ya no corresponde verlo. |
| `core.game_unavailable`, estado inválido o error inesperado | Deshabilitar acciones, mostrar un mensaje seguro y ofrecer recuperación. Evitar mostrar excepciones, códigos o revisiones. |
| `MatchEnded` | Bloquear jugadas y actualizar el detalle. Recuperar el último estado si falta. El cierre también se representa con `StateUpdated` aunque se pierda el aviso. |

Los avisos de presencia se traducen a nombres mediante `userId`. No mueven el turno ni autorizan una jugada. Al recuperar el foco, comprobar el detalle y recuperar el estado si quedó atrás. Al cambiar de partida o identidad, invalidar respuestas HTTP, cargas de módulos y promesas de envío anteriores, retirar suscripciones, cancelar temporizadores y desconectar el hub anterior. Evitar que una respuesta tardía libere una acción de la nueva sesión.

## Ejemplo de integración de 4 en línea

El [estado del motor](../src/GameHub.Api/Application/GameEngines/ConnectFour/DTOs/ConnectFourStateDto.cs) contiene `boardState` y `turn`. El primero es una matriz de 6 filas por 7 columnas. La fila 0 es la superior. Cada celda vale 0 si está vacía, 1 si es roja o 2 si es amarilla. El asiento 1 es rojo y empieza, aunque el dueño ocupe el asiento 2. La habilitación depende de `activeSeats` y del estado de la sesión. El campo `turn` puede seguir teniendo un valor al cierre.

```ts
// connect-four/state.ts
import { z } from 'zod'

const cell = z.literal([0, 1, 2])
export const connectFourState = z.object({
  boardState: z.array(z.array(cell).length(7)).length(6),
  turn: z.literal([1, 2]),
})
export type ConnectFourState = z.infer<typeof connectFourState>
```

1. Usar `connectFourState.safeParse(input.snapshot.state)`. Si falla, mostrar recuperación y bloquear los controles. Leer `board-theme` de las configuraciones congeladas por `name` y usar `optionName` para distinguir `classic` y `dark`. Usar el clásico si falta o es desconocido.
2. Mostrar ambos nombres con su ficha y una marca que permita distinguirlas sin depender del color. Indicar «Tu turno» o el nombre de quien juega. Ofrecer siete botones accesibles por teclado y tacto, uno por columna. Una columna está llena si su celda superior está ocupada. Conservar foco visible, contraste y acceso a los controles en móvil y en ambos temas.
3. Al elegir «Columna 4», convertir a índice 3 y llamar a `input.send({ type: 'PlacePiece', payload: { column: 3 } })`. Si la revisión mostrada es 1, el hub recibe `SendAction("PlacePiece", { column: 3 }, 1)`. Con el tablero inicialmente vacío, ambos clientes deben recibir la revisión 2 con `boardState[5][3] = 1` y `activeSeats = [2]`.
4. Traducir `connect-four.column_full`, `connect-four.invalid_column` y `connect-four.not_your_turn` dentro del módulo. Por ejemplo, «Esa columna está llena. Elegí otra». Limpiar el aviso al volver a jugar o recibir un estado nuevo.
5. Al cerrar, conservar el tablero en modo lectura. Mostrar el resultado de `snapshot.result` con los nombres correspondientes a `winnerSeats`. Distinguir victoria, empate, abandono y cancelación. En una cancelación el resultado es nulo. Si falta el resultado histórico, informar que la partida terminó sin atribuir un ganador.

## Orden de implementación y verificación

| Paso | Cambio | Verificación |
|---|---|---|
| 1 | Agregar `MatchPlay` y `PlayLayout`, extraer el detalle común y trasladar la sesión a la vista de juego. | Repartir la cobertura de `MatchWaitingPage.spec.ts` entre sala y juego. Probar enlaces directos, transición sin doble conexión, permisos, limpieza y ausencia de navegación global en `/play`. |
| 2 | Agregar registro, contrato y carga de `GameHost`. | Resolver por pareja exacta, probar catálogo oculto, versión desconocida, descarga fallida y cambio de partida con un import pendiente. |
| 3 | Exponer el envío desde `useMatchState` y distinguir rechazo, conflicto y pérdida de conexión. | Simular doble clic, dos pestañas, confirmación antes de resolver la promesa, revisiones fuera de orden y reconexión con la misma revisión. |
| 4 | Implementar 4 en línea y sus recursos. | Usar datos reales del contrato, en lugar de los ejemplos con `gameModule: 'c4'` y `state: {}` de las pruebas actuales. Verificar asientos invertidos, columna llena, teclado, móvil y temas. |
| 5 | Completar ingreso, recuperación y final con dos sesiones independientes. | Comprobar inicio automático, reintento manual simulado, victoria, empate, abandono, cancelación con y sin tablero y resultado tras recargar. |

### Recorrido de aceptación con dos invitados

En Playwright, usar dos contextos de navegador aislados para que los invitados no compartan la cookie de sesión.

1. Un invitado crea una sala y el otro entra por invitación. Ambos deben llegar automáticamente a `/matches/:matchId/play` sin navegación global ni código de invitación. Verificar que ven el mismo tablero y que solo puede actuar el asiento 1.
2. Jugar por turnos las columnas visibles **1, 2, 1, 2, 1, 2, 1**. Después de la primera jugada, recargar una vista y comprobar que conserva la ficha.
3. Antes de la segunda jugada, cancelar una salida y comprobar que sigue conectado. Luego confirmar la salida, verificar que se cierra la conexión de juego sin enviar `DELETE` y retomar dentro del plazo. Verificar que se conserva el asiento y que la segunda jugada se puede realizar una única vez.
4. Al terminar, ambos deben ver cuatro fichas rojas en vertical, el asiento 1 ganador y el tablero bloqueado. La revisión final es 8 y se comprueba en el contrato, sin exponerla en pantalla. Volver al listado sin advertencia y reabrir el tablero final.

En ClientGameHub, ejecutar `npm run type-check`, `npm run test:unit -- --run` y `npm run build`. Con la API y sus dependencias locales activas, ejecutar `npm run test:e2e -- --project=chromium`. El recorrido de referencia del servidor está en [RealtimeTests.cs](../tests/GameHub.Api.Tests/Integration/RealtimeTests.cs).

### Cómo incorporar otro juego

1. Revisar la clave del motor, el estado que expone, las acciones aceptadas y los códigos de rechazo. Confirmar si todos los participantes pueden recibir el mismo estado. En juegos con información privada, el servidor debe enviar a cada jugador solo lo que puede ver. Ocultar cartas en la interfaz sería insuficiente.
2. Crear la carpeta del módulo, su entrada, su validador y sus pruebas. Añadir los layouts, controles, recursos y mensajes que requiera el juego. Registrar la entrada pública en `registry.ts`.
3. Probar el nuevo módulo desde la misma ruta y con el mismo ciclo de conexión. Un cambio de presentación no requiere otra versión del motor. Si cambia el contrato de forma incompatible, mantener disponible la entrada anterior para partidas guardadas.
4. Verificar que el alta no haya requerido condicionales por juego en la sala, el transporte o `shared`, y que visitar el catálogo no descargue todos los tableros.
