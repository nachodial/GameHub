# Trabajo pendiente

El [refinamiento](REFINAMIENTO.md) reúne las decisiones de las tres etapas. Los puntos de revisión siguientes requieren comprobación antes de elegir una solución.

## Partidas y concurrencia

- [ ] Prioridad baja. Forzar dos confirmaciones seguidas y ejecutar `MatchPresence.Update` en orden inverso. Verificar que se conserven la fase, los participantes y las conexiones vigentes.
- [ ] Revisar el efecto de `ChangeTracker.Clear()` en el contexto compartido de `MatchBroadcaster` y el costo de releer el tablero después de cada jugada.
- [ ] Evaluar el envío de `ConnectedUsersCountUpdated` mientras se mantiene el semáforo de presencia global.
- [ ] Definir qué cambios de catálogo requieren aumentar `Game.Version` y quién lo hace. Mantener separada la compatibilidad del motor.

## API y operación

- [ ] Cubrir ordenamiento, paginación estable, página fuera de rango y límites de tamaño. Revisar los parámetros de `[AsParameters]` en Scalar y OpenAPI.
- [ ] Medir el costo del listado de partidas y revisar la consistencia de los errores HTTP.
- [ ] Revisar los [pendientes de identidad y sesiones](src/GameHub.Api/Application/Auth/TODO.md) y los límites de solicitudes de ingreso a salas.
- [ ] Verificar publicación Release y construcción de la imagen con la licencia de ImageSharp. Comprobar la persistencia de avatares al recrear el contenedor.
- [ ] Revisar los comandos CLI incompletos.

## A futuro

Los criterios de [modelado futuro](REFINAMIENTO.md#9-criterios-para-el-modelado-futuro) incluyen tiempos de juego, propiedad, historial de acciones y motivos de abandono. También quedan fuera de la entrega actual las amistades, los equipos y la imagen opcional del juego.
