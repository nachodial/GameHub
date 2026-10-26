# TODO

- [ ] tests: proyecto `tests/GameHub.Api.Tests` en GameHub.slnx con unitarias de TryApplySort/PageRequestValidator e integración (página fuera de rango, pageSize > MaxPageSize, visibilidad privada, orden estable entre páginas)
  > Actualizar la expectativa de visibilidad: las partidas privadas ahora se listan para todos; el `JoinCode` no debe exponerse a quien no participa.
- [ ] revisar cómo Scalar/OpenAPI expone los parámetros de `[AsParameters]` en los listados
- [ ] modelar invitación y friendship entre users (no necesario para mvp)

## Matchmaking

- [ ] agregar `ImageUrl` opcional a `Game` (y usarlo en el catálogo del frontend cuando exista)
- [ ] validar los seats al unirse de forma atómica para que dos joins concurrentes no se pisen. Hoy se chequea en memoria y el índice único `(MatchId, Seat)` puede devolver un 500.
- [ ] revisar partidas con `Game.MaxPlayers == null`: no tienen máximo, por lo que nunca se llenan y deben iniciarse manualmente. Definir flujo de inicio y comportamiento en la lista de partidas abiertas.
- [ ] definir cómo pasa una partida de `Pending` a `Started` (hoy sólo un admin puede hacerlo por `PATCH /api/matches/{id}`) y quién puede iniciarla.
- [ ] Obligar que una partida privada tenga contraseña
- [ ] Agregar ratelimiting a los joins de matches

- ForfeitAsync() no sirve, actualmente en una partida por equipos de 2 vs 2, si un jugador abandona pone como que los otros TRES jugadores ganaron. el flujo actual solo serviría en 1vs1.
