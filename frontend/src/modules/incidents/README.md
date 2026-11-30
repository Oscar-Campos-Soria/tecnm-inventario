# Módulo incidents

Consulta de fallas reportadas sobre activos: lista con filtros y detalle con evidencias.

## Rutas (`routes.ts`)

| Ruta | Página | Menú |
| --- | --- | --- |
| `/incidents` | `pages/IncidentsPage.vue` — filtros (título, estado, prioridad, tipo, técnico, solo abiertos) y paginación | "Incidentes", orden 40, `incidents.view` |
| `/incidents/:incidentId` | `pages/IncidentDetailPage.vue` — activo afectado y su estado, panel del equipo (`assets/components/AssetContextPanel.vue`, con `assets.view`: ubicación, quién lo tiene, otros incidentes), detalles, seguimiento con tiempos (abierto / se resolvió en, tardó en asignarse), línea de tiempo (`shared/components/ActivityTimeline.vue`, `GET /api/incidents/{id}/timeline`), evidencias (`shared/components/DocumentList.vue`, `ownerType=INCIDENT`) | — |

## Notas

- Los incidentes se crean desde un ticket (módulo tickets, "Crear incidente"); este módulo aún no tiene acciones de técnico (asignar, cambiar estado, resolver).
- `USUARIO_GENERAL` no tiene `incidents.view`; da seguimiento a sus problemas desde Tickets.

Especificación: `specs/incidents.spec.md`
