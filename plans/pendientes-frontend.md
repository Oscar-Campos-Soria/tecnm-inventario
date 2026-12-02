# Pendientes del frontend tras el merge con profe/main

El frontend se quedó en **Vue 3** (versión de Ero-2). Del lado de profe/main llegaron cambios hechos
para el frontend **React** anterior que no se integraron; lo que falta en Vue se lista aquí.

## 1. Cliente HTTP (`frontend/src/shared/api/http.ts`): **HECHO** (rama `fix/pendientes-backend`)

Equivalente en Vue de `8d94938` (contrato en `docs/FRONTEND-PENDIENTES-SEGURIDAD.md`):

- [x] Refresh único por pestaña y entre pestañas (`navigator.locks.request('tecnm-refresh', …)`; sin él, la promesa por pestaña).
- [x] 401: un refresh y UN reintento; tras refresh 200 o 401 se reintenta; si el reintento da 401, sesión terminada.
- [x] 429, error de red o del servidor al renovar: la petición falla con su mensaje, la sesión sigue.
- [x] Sesión perdida: aviso y navegación a `/login?redirect=` una sola vez (se rearma con el siguiente login).
- [x] `download()` y `postForm()` con la misma lógica (`ensureOk`).
- [x] Mensajes por estado sin `title` ni `errors` automáticos de ASP.NET; primer error de campo del backend
      (`shared/api/problem.ts`, probado con `node --test` en `problem.test.ts`).
- [x] 413 y fallo de red en la petición inicial con mensaje fijo en español.
- [x] 429 en login: "Espera N segundos" (`ApiError.retryAfterSeconds`) y el botón queda bloqueado ese tiempo.
- [x] Tras un refresh correcto se recarga `GET /api/auth/me` (el rol pudo cambiar).
- Sin tests de `http.ts` en sí (depende de `fetch`, cookies y `window`); solo de su lógica pura.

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
- [x] Correctivo que resuelve su incidente en un paso: casilla "Resolver también el incidente #N" en Completar
      (solo CORRECTIVO con incidente abierto; `canResolveIncident`, `validateComplete`).

## 3. Confirmaciones con `window.confirm`: **HECHO**

Los 16 `window.confirm` de la SPA usan `confirmDialog()` (`shared/hooks/useConfirm.ts`), un `UiModal` compartido
montado una vez en `App.vue` (`shared/components/UiConfirmHost.vue`).

## 4. Tests de componentes

- Solo existe `modules/maintenance/logic.test.ts` (lógica pura). Ningún componente `.vue` tiene tests, y ningún
  módulo de Ero-2 tiene tests de ningún tipo.
- Probar componentes (montaje, interacción) requiere un paquete (`@vue/test-utils` + un runner con DOM): proponerlo y
  aprobarlo antes (regla 10). Mientras tanto, extraer a `logic.ts`/funciones puras lo que se pueda probar con `node --test`.
