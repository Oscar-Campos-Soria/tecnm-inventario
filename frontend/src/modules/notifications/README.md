# Módulo notifications (avisos)

Avisos propios de cada usuario: la campana del encabezado muestra los no leídos y el
panel los agrupa por tipo; esta pantalla es el historial completo con filtro y paginación.

## Rutas (`routes.ts`)

| Ruta | Página | Menú |
| --- | --- | --- |
| `/notificaciones` | `views/NotificationsPage.vue` — historial con filtro por tipo y paginación | — (se llega desde la campana) |

## Permisos

- `notifications.use` (ADMIN, TECNICO y USUARIO_GENERAL): ver y marcar las propias.
  El servidor solo devuelve los avisos del usuario de la sesión y responde 404 al marcar uno ajeno.

## Piezas compartidas

- `shared/api/notifications.ts`: cliente HTTP (`GET /api/notifications`, `unread-count`,
  `POST /{id}/read`, `POST /read-all`).
- `shared/realtime/notificationsLogic.ts`: lógica pura (agrupar por tipo, títulos en español,
  preferencia de sonido en `localStorage` con clave `tecnm.notificaciones.sonido`, apagado por omisión).
- `shared/realtime/notificationsHub.ts`: conexión SignalR al hub `/api/hubs/notifications` (solo recibe
  `{ unread }`); si no conecta, consulta `unread-count` cada 30 s; se detiene al cerrar sesión.
- `shared/realtime/notificationsStore.ts`: estado compartido de la campana (contador, sonido y una sola conexión aunque haya campana en móvil y escritorio).
- `shared/components/NotificationBell.vue`: campana del encabezado (escritorio y móvil).

## Pantalla

- Campana: contador de no leídos con `aria-live="polite"`, panel con los no leídos agrupados por
  tipo (título en español, nunca el tipo técnico), marcar uno, marcar todo y enlace al historial.
- Historial: filtro por tipo, paginación de 20, marcar uno o todos; los avisos leídos se ven sin resaltado.
