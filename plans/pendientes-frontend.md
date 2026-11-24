# Pendientes del frontend tras el merge con profe/main

El frontend se quedó en **Vue 3** (versión de Ero-2). Del lado de profe/main llegaron cambios hechos
para el frontend **React** anterior que no se integraron: hay que reimplementarlos en Vue.
Este archivo solo los lista; no hay código hecho.

## 1. Cliente HTTP (`frontend/src/shared/api/http.ts`): commit `8d94938` de profe/main

En React estaba resuelto en `http.ts`; el `http.ts` de Vue tiene solo una parte. Detalle de cada caso,
con códigos y mensajes exactos: `docs/FRONTEND-PENDIENTES-SEGURIDAD.md`.

| Comportamiento | Vue hoy | Pendiente |
|---|---|---|
| Un solo refresh en vuelo por pestaña | Sí (`refreshInFlight`) | — |
| Refresh único **entre pestañas** con `navigator.locks.request('tecnm-refresh', …)`; sin `navigator.locks`, solo la promesa por pestaña | No | Implementar |
| 401: un refresh y **un** reintento; si el reintento da 401, sesión terminada | Parcial (reintenta siempre, aunque el refresh falle) | Distinguir "refresh 401" de "refresh 429 / error de red" |
| Un **429** o un error de red al renovar **no cierran la sesión**: la petición falla con su mensaje (espera / conexión) | No: cualquier 401 tras el reintento cierra sesión | Implementar |
| 429 en login: mensaje con los segundos de `Retry-After`, sin reintento | No | Implementar (+ deshabilitar el botón de login ese tiempo) |
| Sesión perdida: avisar y navegar a `/login` **una sola vez** (`sessionLostNotified`) | No (cada 401 navega) | Implementar, conservando el `?redirect=` de Vue |
| `download()` con la misma lógica de 401 (un refresh, un reintento, una navegación) | Tiene su propia rama | Unificar |
| Mensajes en español por estado (`STATUS_MESSAGES`); nunca el `title` ni los `errors` automáticos de ASP.NET; sí el primer error de FluentValidation | Usa `detail ?? title ?? "Error N"` | Implementar |
| 403 sin cuerpo, 413 y errores de red en la petición inicial con mensaje fijo en español | No | Implementar |

**Tests:** `8d94938` traía `http.test.ts` con 16 casos sobre Vitest (A1-A12: 429, refresh único,
navigator.locks, download, mensajes). Vitest **no** se integró (no es dependencia aprobada del frontend
Vue; regla 10). Para recuperarlos hay que proponer y aprobar un runner de tests de frontend.

## 2. Mantenimiento (M.1 a M.5 de profe/main): pantallas sobre la API nueva

Los commits M.1-M.5 solo traían backend. El backend de mantenimiento es ahora el de M.1-M.5, así que las
pantallas Vue de Ero-2 (módulo `maintenance` y la sección de mantenimiento de la ficha del activo) llaman
a endpoints que ya no existen.

- **Commit aparte, después del merge (decisión 1b):** adaptar `api.ts` y esas pantallas a la API nueva.
  Antes se entrega la lista de llamadas que cambian (endpoint viejo -> nuevo) para aprobarla.
- Funciones de M.1-M.5 sin pantalla todavía (entran en esa adaptación o quedan para después):
  - Listado paginado con filtros (`GET /api/maintenance`) y detalle (`GET /api/maintenance/{id}`).
  - Calendario (`GET /api/maintenance/schedule`): vencidos, próximos y preventivos sin programar.
  - Programar (`POST /api/maintenance`), iniciar uno programado (`POST /{id}/start`) o directo
    (`POST /start`), cerrar (`POST /{id}/complete`), cancelar con motivo (`POST /{id}/cancel`).
  - Editar (`PUT /{id}`) y borrar (`DELETE /{id}`) con `expectedVersion`; mensaje claro ante 409.
  - Lista de técnicos (`GET /api/maintenance/technicians`).
  - Permisos separados: `maintenance.view`, `maintenance.manage`, `maintenance.delete` (menú y botones).
  - Avisos de negocio: "un solo mantenimiento en curso por activo", activo bloqueado en EN_MANTENIMIENTO,
    no se puede mover/asignar/dar de baja con un mantenimiento en curso.
  - Evidencias (documentos `MAINTENANCE`) en el detalle.
