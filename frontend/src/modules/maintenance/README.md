# Módulo maintenance

Mantenimientos de activos con el flujo M.1-M.5 del backend: programar, iniciar, completar o cancelar,
más el registro retroactivo de algo ya hecho. Especificación: `specs/maintenance.spec.md`.

## Estructura

| Archivo | Para qué |
| --- | --- |
| `routes.ts` | Rutas `/maintenance` y `/maintenance/:maintenanceId` |
| `api.ts` | Llamadas a `/api/maintenance` (todas las de la tabla de endpoints) |
| `types.ts` | Tipos de listado, detalle, calendario, cuerpos y respuestas |
| `logic.ts` | Lógica pura sin Vue ni `http`: acciones por estado y permiso, fechas, validaciones, cuerpos, filtros ↔ URL, avisos |
| `logic.test.ts` | Tests de `logic.ts` con `node --test` (`npm test`), sin paquetes |
| `useMaintenanceAction.ts` | Envío de una acción: sin doble envío y error clasificado (409 de versión / documentos / resto); catálogo de tipos |
| `pages/MaintenancePage.vue` | Pestañas Calendario y Lista; botones "Iniciar ahora" y "Programar mantenimiento" (manage) |
| `pages/MaintenanceDetailPage.vue` | Detalle con las acciones del estado actual y las evidencias |
| `components/MaintenanceCalendar.vue` | Vencidos, próximos y preventivos sin programar (ventana 30/60/90 días) |
| `components/MaintenanceList.vue` | Lista paginada con filtros sincronizados con la URL |
| `components/MaintenanceStatusChip.vue` | Chip de estado |
| `components/ScheduleModal.vue`, `StartDirectModal.vue`, `RecordModal.vue` | Altas: programar, iniciar ahora, registrar algo ya hecho |
| `components/StartModal.vue`, `CompleteModal.vue`, `CancelModal.vue`, `EditModal.vue`, `DeleteModal.vue` | Acciones del detalle |
| `components/ConflictBanner.vue` | Error dentro del modal; "Recargar" solo en 409 de versión |
| `components/AssetPicker.vue`, `TechnicianSelect.vue`, `IncidentSelect.vue` | Selectores |

La sección "Mantenimiento" de la ficha del activo (`modules/assets/components/AssetMaintenanceSection.vue`) y
el aviso del modal de baja (`AssetDisposalSection.vue`) reutilizan `api.ts`, `logic.ts` y los modales de aquí.

## Rutas y permisos

| Ruta | Página | Permiso | Menú |
| --- | --- | --- | --- |
| `/maintenance` | `MaintenancePage.vue` (`?tab=calendario|lista`, `days`, filtros) | `maintenance.view` | "Mantenimiento", área Soporte, orden 45 |
| `/maintenance/:maintenanceId` | `MaintenanceDetailPage.vue` | `maintenance.view` | — |

- `maintenance.view` (ADMIN, TECNICO, RESPONSABLE_AREA): calendario, lista y detalle.
- `maintenance.manage` (ADMIN, TECNICO): altas, iniciar, completar, cancelar, editar, lista de técnicos y evidencias.
  Sin manage no se muestra la sección de evidencias (listar y subir lo exige el backend).
- `maintenance.delete` (ADMIN): eliminar (borrado lógico).
- Los permisos salen de `useAuth().hasPermission` (`GET /api/auth/me`); ocultar un botón es solo UX: el servidor valida.

## Flujo de estados

```
PROGRAMADO ──iniciar──▶ EN_CURSO ──completar──▶ COMPLETADO
    │                      │
    └──────cancelar────────┴──────────────────▶ CANCELADO
registro retroactivo ─────────────────────────▶ COMPLETADO
```

`maintenanceActions(item, perms)` decide los botones del detalle:

| Estado | Con manage | Con delete |
| --- | --- | --- |
| PROGRAMADO | Iniciar, Editar (fecha, tipo, técnico, descripción), Cancelar | Eliminar |
| EN_CURSO | Completar, Editar (técnico y descripción), Cancelar | — (el backend responde 400) |
| COMPLETADO / CANCELADO | — | Eliminar |
| Activo borrado lógicamente | — | Eliminar (si no está EN_CURSO) |

- Iniciar pasa el activo a EN_MANTENIMIENTO; completar o cancelar lo liberan según incidentes, otro mantenimiento
  en curso y asignación (`AssetReleasePolicy` del backend). El aviso tras la acción usa `released` y `assetStatusCode`.
- El registro retroactivo no cambia el estado del activo ni resuelve el incidente (solo lo vincula).
- Un solo EN_CURSO por activo: "Iniciar ahora" se oculta en la ficha si ya hay uno.

## Reglas de la UI

- Toda escritura envía la `version` que se está viendo. 409 de versión → mensaje y botón "Recargar" (vuelve a pedir
  el detalle y cierra el modal); nunca se reintenta solo. 409 por documentos al borrar → mensaje tal cual, sin "Recargar".
- El PUT envía siempre todos los editables del estado (`buildUpdateBody`): técnico y descripción vacíos van como `null`
  explícito (los borra; el formulario avisa); en EN_CURSO se omiten `scheduledAt` y `maintenanceTypeId` (omitidos = sin cambio).
- Fechas: solo fecha, a mediodía local en ISO UTC; se muestran en hora local. Al editar sin tocar la fecha se reenvía
  la guardada tal cual. En el registro retroactivo, si la fecha es **hoy** se envía el instante actual
  (`performedAtToIso`), porque mediodía podría quedar en el futuro.
- Programar con fecha pasada no se bloquea: aviso "La fecha ya pasó, quedará como vencido."
- Costo: ≥ 0, máximo 2 decimales, punto decimal (con coma, mensaje propio). Motivo de cancelación obligatorio, ≤ 500, con contador.
- Desde y hasta de la lista son días locales; se envían como inicio y fin del día local (`toApiFilters`).

## Endpoints usados

| Método | Ruta | Permiso | Dónde |
| --- | --- | --- | --- |
| GET | `/api/maintenance?pageNumber&pageSize&assetId&status&maintenanceTypeId&performedBy&from&to&search&onlyOpen` | view | Lista, ficha del activo, aviso de baja |
| GET | `/api/maintenance/{id}` | view | Detalle |
| GET | `/api/maintenance/schedule?days=N` | view | Calendario |
| GET | `/api/maintenance/technicians` | manage | `TechnicianSelect`, filtro de técnico |
| POST | `/api/maintenance` | manage | Programar |
| POST | `/api/maintenance/start` | manage | Iniciar ahora |
| POST | `/api/maintenance/record` | manage | Registrar mantenimiento realizado (ficha del activo) |
| POST | `/api/maintenance/{id}/start` | manage | Iniciar un programado |
| POST | `/api/maintenance/{id}/complete` | manage | Completar |
| POST | `/api/maintenance/{id}/cancel` | manage | Cancelar |
| PUT | `/api/maintenance/{id}` | manage | Editar |
| DELETE | `/api/maintenance/{id}?expectedVersion=N` | delete | Eliminar |
| GET | `/api/catalogs` | sesión | Tipos de mantenimiento |
| GET | `/api/assets?search=` | `assets.view` | `AssetPicker` |
| GET | `/api/incidents?assetId&onlyOpen` | `incidents.view` | `IncidentSelect` (abiertos al iniciar; cualquiera al registrar) |
| `/api/documents` (`MAINTENANCE`) | — | manage | Evidencias en el detalle (`DocumentList`) |

## Tests

`npm test` (desde `frontend/`): `node --test` sobre `src/**/*.test.ts`, revisados también por `vue-tsc -b`
(`tsconfig.test.json`). Cubren la lógica pura; los componentes no tienen tests (ver `plans/pendientes-frontend.md`).
