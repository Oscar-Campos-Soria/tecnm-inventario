# Spec UI — Incidentes

Contrato backend: ../../../../../backend/Modules/Incidents/specs/incidents.spec.md

## Propósito
Consultar las fallas reportadas sobre activos: lista con filtros y detalle con seguimiento y evidencias.

## Rutas y permisos
- `/incidents` (menú "Incidentes", grupo Soporte, orden 40): requiere `incidents.view`.
- `/incidents/:incidentId`: detalle (sin entrada de menú).
- `USUARIO_GENERAL` no tiene `incidents.view`; da seguimiento desde Tickets.
- El panel del equipo en el detalle requiere `assets.view`.

## Flujos
- Listar con filtros por título, estado, prioridad, tipo, técnico y "solo abiertos", con paginación.
- Detalle: activo afectado y su estado, panel del equipo (ubicación, quién lo tiene, otros incidentes), detalles, seguimiento con tiempos (abierto, se resolvió en, tardó en asignarse), línea de tiempo y evidencias.
- Los incidentes se crean desde un ticket ("Crear incidente"); esta pantalla no asigna, cambia estado ni resuelve.

## Reglas de UI
- Chips de estado con `StatusChip`.
- Estados de carga, vacío y error de la lista y del detalle.
- Las evidencias se muestran con `DocumentList` (`ownerType=INCIDENT`).

## Criterios de aceptación
- [ ] Cada filtro de la lista acota los resultados y "solo abiertos" oculta los cerrados.
- [ ] El detalle muestra la línea de tiempo y las evidencias del incidente.
- [ ] Sin `assets.view` no aparece el panel del equipo.
- [ ] Sin `incidents.view` no se accede a la lista.
- [ ] No hay botones de asignar ni resolver en esta pantalla.
