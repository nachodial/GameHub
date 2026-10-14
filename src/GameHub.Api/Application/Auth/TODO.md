Login: el refresh token del guest anterior queda válido en BD (huérfano). Es poco grave.
Limpieza: los guests abandonados y los refresh tokens expirados se acumulan.
Logout de un guest: descarta ese usuario y el siguiente initGuest crea otro.
Manejar ratelimit para register y anónimo ademas de limite de intentos de login.
Validar realmente el email
crear un background job para limpiar los refresh tokens expirados y los guests abandonados.
