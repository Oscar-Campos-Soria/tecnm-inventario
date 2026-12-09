# Spec UI — Perfil

## Propósito
Mostrar los datos de la cuenta y, a administradores, generar el código de un solo uso para la CLI `tecnm`.

## Rutas y permisos
- `/profile` (título "Mi perfil"): cualquier usuario con sesión; sin entrada de menú, se abre desde el nombre del usuario en el pie del menú lateral.
- "Código para la CLI": solo ADMIN (`users.view`).

## Flujos
- Ver la sección "Cuenta" en solo lectura (nombre y correo vienen de LoginControl; el rol, de la configuración del servidor).
- Pulsar "Generar código para la CLI" (`POST /api/cli/codes`): se muestra el código una sola vez con cuenta regresiva de 5 minutos y botón "Copiar".
- La CLI canjea el código una vez para acciones de administrador.

## Reglas de UI
- Carga: "Cargando perfil…"; error: "No se pudo cargar tu perfil." con `role="alert"`.
- El botón de generar se deshabilita mientras genera (sin doble envío).
- Si falla el portapapeles: "No se pudo copiar; selecciónalo y cópialo a mano."
- Error al generar: "No se pudo generar el código."
- Sin `users.view` la sección de CLI no se muestra.

## Criterios de aceptación
- [ ] Cualquier usuario autenticado abre `/profile` y ve sus datos.
- [ ] Un usuario no administrador no ve la sección de CLI.
- [ ] El código se muestra con cuenta regresiva y deja de ser utilizable en pantalla al terminar.
- [ ] Copiar funciona o muestra el aviso de copia manual.
- [ ] Un doble clic no genera dos códigos.
