# Trabajo pendiente

Las [decisiones de diseño](docs/decisiones.md) explican las reglas vigentes y los criterios para cambios futuros.

## Partidas y concurrencia

- [ ] Incorporar la elección manual como regla de sala que el creador puede habilitar. Por defecto el motor asigna el asiento. Con la regla habilitada, permitir elegir un lugar libre al ingresar o cambiar el propio en espera. El motor define los lugares válidos y su relación con los equipos. Validar la disponibilidad bajo el bloqueo de la partida y notificar los cambios a la sala.
- [ ] Definir cómo se coordina la elección con el inicio automático al completar el cupo, también para ingresos por invitación. Dejar el intercambio entre dos jugadores para una etapa posterior.
- [ ] Prioridad baja. Forzar dos confirmaciones seguidas y ejecutar `MatchPresence.Update` en orden inverso. Verificar que se conserven la fase, los participantes y las conexiones vigentes.
- [ ] Revisar el efecto de `ChangeTracker.Clear()` en el contexto compartido de `MatchBroadcaster` y el costo de releer el tablero después de cada jugada.
- [ ] Evaluar el envío de `ConnectedUsersCountUpdated` mientras se mantiene el semáforo de presencia global.
- [ ] Definir qué cambios de catálogo requieren aumentar `Game.Version` y quién lo hace. Mantener separada la compatibilidad del motor.

## API y operación

- [ ] Evitar el desbordamiento de `(page - 1) * pageSize` en `ToPagedAsync`. Probar orden estable, empates, páginas fuera de rango y límites de tamaño.
- [ ] Revisar parámetros de `[AsParameters]` y autorización de rutas anónimas en Scalar y OpenAPI. Comprobar el registro de validadores de solicitudes.
- [ ] Medir el costo del listado de partidas y revisar la consistencia de los errores HTTP.
- [ ] Revisar los [pendientes de identidad y sesiones](src/GameHub.Api/Application/Auth/TODO.md) y los límites de solicitudes de ingreso a salas.
- [ ] Verificar publicación Release y construcción de la imagen con la licencia de ImageSharp. Comprobar la persistencia de avatares al recrear el contenedor.
- [ ] Verificar cómo aprovisionar el catálogo y el administrador en una base nueva de producción. Probar las migraciones con una copia representativa y definir la presentación de finales históricos sin resultado registrado.
- [ ] Evaluar una comprobación de disponibilidad de dependencias separada de `/health`.
- [ ] Separar en CI las pruebas que requieren PostgreSQL, incluidas `ConnectFourGameTests` y `GameActionPipelineTests`.
- [ ] Revisar los comandos CLI incompletos.

## A futuro

Consultar los [criterios para cambios futuros](docs/decisiones.md#criterios-para-cambios-futuros) antes de abordar tiempos de juego, propiedad, historial o motivos de abandono. También quedan fuera del alcance actual las amistades, los equipos, los espectadores, la ejecución externa y la imagen opcional del juego.
