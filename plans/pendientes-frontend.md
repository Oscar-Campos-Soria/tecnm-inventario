# Pendientes del frontend tras el merge con profe/main

El frontend se quedó en **Vue 3** (versión de Ero-2). Del lado de profe/main llegaron cambios hechos
para el frontend **React** anterior que no se integraron; lo que falta en Vue se lista aquí.

## 1. Cliente HTTP (`frontend/src/shared/api/http.ts`): commit `8d94938` de profe/main

**Pendiente.** El `http.ts` de Vue no ha cambiado desde el merge (último commit `617dc4f`). Detalle de cada caso,
con códigos y mensajes exactos: `docs/FRONTEND-PENDIENTES-SEGURIDAD.md`.

| Comportamiento (React, `8d94938`) | Vue hoy | Pendiente |
|---|---|---|
| Un solo refresh en vuelo por pestaña | Sí (`refreshInFlight`, `http.ts:98-111`) | — |
| Refresh único **entre pestañas** con `navigator.locks.request('tecnm-refresh', …)`; sin `navigator.locks`, solo la promesa por pestaña | No | Implementar |
| 401: un refresh y **un** reintento; si el reintento da 401, sesión terminada | Parcial: `send()` reintenta una vez aunque el refresh falle (`http.ts:136-138`) | Distinguir "refresh 401" de "refresh 429 / error de red" |
| Un **429** o un error de red al renovar **no cierran la sesión**: la petición falla con su mensaje | No: un 401 tras el reintento cierra sesión sin importar por qué falló el refresh | Implementar |
| 429 en login: mensaje con los segundos de `Retry-After`, sin reintento | No | Implementar (+ deshabilitar el botón de login ese tiempo) |
| Sesión perdida: avisar y navegar a `/login` **una sola vez** (`sessionLostNotified`) | No: cada 401 llama a `sessionLost()` | Implementar, conservando el `?redirect=` de Vue |
| `download()` con la misma lógica de 401 | Parcial: ya usa `send()` (un refresh y un reintento), pero tiene su propia rama de 401 | Unificar con `handleResponse` |
| Mensajes en español por estado (`STATUS_MESSAGES`); nunca el `title` ni los `errors` automáticos de ASP.NET; sí el primer error de FluentValidation | Usa `errors[0] ?? detail ?? title ?? "Error N"` | Implementar |
| 403 sin cuerpo, 413 y errores de red en la petición inicial con mensaje fijo en español | No: un 403 de política sin cuerpo se ve "Error 403" | Implementar. El 403 de política lo corrige además el bloque G del backend (403 con `detail`) |

**Tests:** `8d94938` traía `http.test.ts` con 16 casos sobre Vitest (A1-A12). Vitest **no** se integró.
Hoy existe `node --test` (`npm test`) para lógica pura; `http.ts` depende de `fetch`, `document.cookie` y
`window.location`, así que probarlo con `node --test` exige simularlos a mano o aprobar un runner con DOM.

## 2. Mantenimiento (M.1-M.5 + registro retroactivo): **HECHO**

Commits `5f6f931` (A), `bb5687d` (B), `2ac0236` (C), `57ace8b` (D) y `ab0f023` (E). Detalle en
`frontend/src/modules/maintenance/README.md`.

- [x] API y tipos nuevos; lógica pura con tests `node --test` (A).
- [x] Calendario y lista con filtros en la URL; detalle de solo lectura con evidencias (B).
- [x] Acciones del detalle con modales: iniciar, completar, cancelar, editar, borrar; 409 con "Recargar"; aviso de liberación del activo (C).
- [x] Ficha del activo: lista compacta, aviso de EN_CURSO, registrar realizado (`POST /record`), programar e iniciar ahora;
      ficha robusta si falla `/api/catalogs`; fuera el código viejo (`legacy.ts`, `ScheduledMaintenance.vue`) (D).
- [x] Aviso en el modal de baja: EN_CURSO bloquea; PROGRAMADOS se cancelarán (E).
- [x] Permisos separados `maintenance.view` / `manage` / `delete` en menú, rutas, dashboard y botones.
- [ ] Correctivo que resuelve su incidente en un paso: depende del backend (`plans/pendientes-backend.md`).

## 3. Confirmaciones con `window.confirm` (secciones de Ero-2 en la ficha del activo)

Sustituir por `UiModal`, como ya se hizo en mantenimiento:

- `modules/assets/components/AssetComponentsSection.vue:82` (retirar / eliminar componente).
- `modules/assets/components/AssetSoftwareSection.vue:74` (desinstalar software).
- `modules/assets/components/AssetWarrantySection.vue:81` (eliminar garantía).

## 4. Tests de componentes

- Solo existe `modules/maintenance/logic.test.ts` (lógica pura). Ningún componente `.vue` tiene tests, y ningún
  módulo de Ero-2 tiene tests de ningún tipo.
- Probar componentes (montaje, interacción) requiere un paquete (`@vue/test-utils` + un runner con DOM): proponerlo y
  aprobarlo antes (regla 10). Mientras tanto, extraer a `logic.ts`/funciones puras lo que se pueda probar con `node --test`.
