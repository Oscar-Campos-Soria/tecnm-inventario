# Pendientes del backend tras el merge con profe/main

## HECHO: registro retroactivo de mantenimiento ya realizado

- `POST /api/maintenance/record` (`maintenance.manage`): nace COMPLETADO, no cambia el estado del activo
  ni el del incidente (solo lo vincula); regla 19 (lock del activo primero); auditoría INSERT.
  Código: `backend/Features/Maintenance/RecordMaintenance/`. Tests: `Integration/MaintenanceRecordTests.cs` (20).
- Pendiente en el frontend (commit D): usarlo desde "Registrar mantenimiento" de la ficha del activo.

<details><summary>Diseño original</summary>


- **Primer bloque de backend después de 1b** (adaptación de las pantallas Vue de mantenimiento).
- Hoy no se puede capturar un mantenimiento que ya ocurrió: `POST /api/maintenance` programa,
  `POST /start` lo deja EN_CURSO "ahora" y `complete` fija `performed_at` en el momento del cierre
  (no acepta `performedAt`). La pantalla anterior de Ero-2 sí lo permitía (fecha de realización).
- Diseñar: alta directa en COMPLETADO con `startedAt`/`performedAt` pasados (no futuros,
  `performed_at >= started_at`, CHECK `ck_maintenance_records_completado`), sin bloquear el activo
  ni cambiar su estado, con auditoría INSERT y permiso `maintenance.manage`. Decidir si se permite
  con un mantenimiento EN_CURSO del mismo activo y cómo cuenta en el calendario de preventivos.


</details>

## Correctivo que resuelve su incidente en un paso

- **Origen:** Ero-2 (`CreateMaintenance` con `ResolveIncident` / `IncidentSolution`, commit `cbebc14`).
  Se retiró al adoptar el flujo de mantenimiento M.1-M.5 de profe/main.
- **Reimplementar como opción de `CompleteMaintenance`:** al cerrar un correctivo ligado a un incidente
  (`incident_id`), poder resolver ese incidente en la misma transacción, con su solución.
- Debe cumplir la regla 19 (el activo es el primer lock; `AssetReleasePolicy` decide el estado final con el
  mantenimiento y el incidente excluidos del conteo) y auditar el incidente y el mantenimiento.
- Si la resolución falla, no queda nada (ni el cierre del mantenimiento). Tests: éxito, fallo atómico y
  carrera con `ResolveIncident` del mismo incidente.
