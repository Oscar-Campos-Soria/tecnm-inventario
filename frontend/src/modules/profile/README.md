# Módulo profile

Ruta `/profile` (cualquier usuario con sesión; sin entrada en el menú, se abre desde el nombre en el pie
del menú lateral).

- Datos de la cuenta (solo lectura: nombre y correo vienen de LoginControl; el rol, de `Auth:AdminEmails`).
- Solo ADMIN (`users.view`): «Generar código para la CLI» (`POST /api/cli/codes`). Muestra el código una vez, con cuenta
  regresiva (5 min) y botón copiar; la CLI `tecnm` lo canjea una sola vez para acciones de administrador.

API: `GET /api/auth/profile`, `POST /api/cli/codes`.
