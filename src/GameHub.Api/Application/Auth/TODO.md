# Identidad y sesiones

La rotación del refresh token y la conservación de identidad al registrar una cuenta están cubiertas por [RefreshTokenTests](../../../../tests/GameHub.Api.Tests/Integration/RefreshTokenTests.cs).

- [ ] Definir qué sesiones conservar al iniciar sesión con otra identidad, registrar una cuenta o cerrar la sesión de invitado. Revocar una cookie de actualización no elimina al usuario.
- [ ] Definir la retención de invitados y del historial de partidas antes de eliminar usuarios. La relación de participante a usuario tiene borrado en cascada.
- [ ] Planificar la limpieza de tokens vencidos o revocados.
- [ ] Revisar límites de solicitudes para creación de invitados, registro e inicio de sesión.
- [ ] Definir verificación de correo y normalización de correo y apodo en registro y edición de perfil.
