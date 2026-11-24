# Pendientes del backend tras el merge con profe/main

## Correctivo que resuelve su incidente en un paso

- **Origen:** Ero-2 (`CreateMaintenance` con `ResolveIncident` / `IncidentSolution`, commit `cbebc14`).
  Se retiró al adoptar el flujo de mantenimiento M.1-M.5 de profe/main.
- **Reimplementar como opción de `CompleteMaintenance`:** al cerrar un correctivo ligado a un incidente
  (`incident_id`), poder resolver ese incidente en la misma transacción, con su solución.
- Debe cumplir la regla 19 (el activo es el primer lock; `AssetReleasePolicy` decide el estado final con el
  mantenimiento y el incidente excluidos del conteo) y auditar el incidente y el mantenimiento.
- Si la resolución falla, no queda nada (ni el cierre del mantenimiento). Tests: éxito, fallo atómico y
  carrera con `ResolveIncident` del mismo incidente.
