# Pendientes del backend tras el merge con profe/main

## HECHO: registro retroactivo de mantenimiento ya realizado

- `POST /api/maintenance/record` (`maintenance.manage`), commit `a433876`: nace COMPLETADO, no cambia el estado
  del activo ni el del incidente (solo lo vincula); regla 19 (lock del activo primero); auditoría INSERT.
  Código: `backend/Features/Maintenance/RecordMaintenance/`. Tests: `Integration/MaintenanceRecordTests.cs` (20).
- Usado por el frontend desde "Registrar mantenimiento realizado" en la ficha del activo (commit `57ace8b`).

## Correctivo que resuelve su incidente en un paso

- **Origen:** Ero-2 (`CreateMaintenance` con `ResolveIncident` / `IncidentSolution`, commit `cbebc14`).
  Se retiró al adoptar el flujo de mantenimiento M.1-M.5 de profe/main.
- **Reimplementar como opción de `CompleteMaintenance`:** al cerrar un correctivo ligado a un incidente
  (`incident_id`), poder resolver ese incidente en la misma transacción, con su solución.
- Debe cumplir la regla 19 (el activo es el primer lock; `AssetReleasePolicy` decide el estado final con el
  mantenimiento y el incidente excluidos del conteo) y auditar el incidente y el mantenimiento.
- Si la resolución falla, no queda nada (ni el cierre del mantenimiento). Tests: éxito, fallo atómico y
  carrera con `ResolveIncident` del mismo incidente.

## Deuda del código de Ero-2 (revisión tras el merge)

De mayor a menor riesgo.

1. **Comprobación de DADO_DE_BAJA sin `AssetRowLock` (regla 19).** Leen el estado del activo sin bloquearlo, así que una
   baja concurrente puede colarse entre la comprobación y la escritura:
   - `Features/Components/Shared/ComponentRules.cs:23`
   - `Features/Software/Installations/InstallSoftware/InstallSoftwareHandler.cs:37`
   - `Features/Software/Licenses/AssignLicense/AssignLicenseHandler.cs:42`
   - `Features/Tickets/CreateTicket/CreateTicketHandler.cs:59`
2. **`tecnm admin` (CLI, `backend/tools/TecnmCli/Deployment.cs:389-420`):** no pasa usuario ni correo a minúsculas
   (regla 21: login sin mayúsculas) y escribe en `app_users` sin `audit_log`. No verificado: si al reactivar se
   revocan los `refresh_tokens`.
3. **Tests de 403 por política (regla 21)** en los endpoints de escritura de Tickets, Software, Components, Inventory,
   Users, Disposals y BulkImport. Hoy solo hay comprobaciones dentro de handlers y el test genérico de
   `/api/auth/register`.
4. **Tests de Inventory:** crear sesión, escanear, marcar no encontrado, cerrar y ajustar no tienen tests (solo cancelar).
5. **Regla 13 en Tickets e Inventory:** los handlers abren su propia transacción sin ser `ITransactionalCommand` y sin la
   justificación de la regla 19 (no cambian el estado de un activo); los hooks de `ITransactionHooks` no funcionarían.
   - Tickets: `AddTicketComment`, `AssignTicket`, `CreateTicket`, `LinkTicketIncident`, `ResolveTicket`,
     `UpdateTicketPriority`, `UpdateTicketStatus`.
   - Inventory: `CreateInventorySession`, `Scan`, `MarkNotFound`, `Close`, `Adjust`.
6. **Historial de un activo borrado da 404** (`Features/History/GetAssetTimeline/GetAssetTimelineHandler.cs:26`): comprueba
   que el activo exista con el filtro "SoftDelete" activo. La regla 20 admite esa excepción, pero exige que esté comentada
   (o, mejor, mostrar el historial también del activo borrado).
7. ~~**403 sin cuerpo** en `[Authorize(Policy = …)]`~~ — **HECHO (bloque G):** `Common/Authorization/ProblemDetailsAuthorizationResultHandler.cs`
   responde 403 `application/problem+json` con "No tienes permiso para realizar esta acción." (detalle solo en el log);
   sin sesión, 401 como antes. Tests: `Integration/ForbiddenProblemDetailsTests.cs`.
8. **MSB3030 en builds incrementales:** revisar si `TecnmInventario.Api.csproj` incluye `tests/**/bin` como contenido (Lote 6).
