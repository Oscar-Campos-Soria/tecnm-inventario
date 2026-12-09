# Pendientes del backend tras el merge con profe/main

## HECHO: registro retroactivo de mantenimiento ya realizado

- `POST /api/maintenance/record` (`maintenance.manage`), commit `a433876`: nace COMPLETADO, no cambia el estado
  del activo ni el del incidente (solo lo vincula); regla 19 (lock del activo primero); auditoría INSERT.
  Código: `backend/Modules/Maintenance/` (`MaintenanceService.RecordMaintenanceAsync`). Tests: `Integration/MaintenanceRecordTests.cs` (20).
- Usado por el frontend desde "Registrar mantenimiento realizado" en la ficha del activo (commit `57ace8b`).

## HECHO: correctivo que resuelve su incidente en un paso

- `POST /api/maintenance/{id}/complete` con `resolveIncident: true` + `incidentSolution` (obligatoria). Solo CORRECTIVO
  con `incident_id` y el incidente abierto (si no, 400). Con el activo ya bloqueado (regla 19) resuelve el incidente
  antes de tocar el registro, audita ambos y la liberación ya no lo cuenta. Todo en la transacción del cierre.
- Tests: `Integration/MaintenanceResolveIncidentTests.cs` (éxito, 400 sin cambios, validación, fallo atómico con
  auditoría simulada que falla, carrera con `ResolveIncident`).

## Deuda del código de Ero-2 (revisión tras el merge)

De mayor a menor riesgo.

Todo HECHO en la rama `fix/pendientes-backend` salvo lo indicado.

1. ~~**Comprobación de DADO_DE_BAJA sin `AssetRowLock` (regla 19).**~~ — **HECHO:** `AssetRowLock.LockForCheckAsync`
   (lock sin lectura, sin efecto en InMemory) antes de comprobar el estado en `ComponentRules.EnsureAssetInServiceAsync`,
   `InstallSoftware` (sustituye a `InstallationRules.LockAssetAsync`), `AssignLicense` (activo primero, después la licencia)
   y `CreateTicket`. Sin test de carrera propio.
2. ~~**`tecnm admin` (CLI)**~~ — **HECHO:** usuario y correo en minúsculas; una sola sentencia hace alta o reactivación,
   revoca los `refresh_tokens` vigentes (cambió la contraseña) y escribe `audit_log` (INSERT/UPDATE, sin secretos).
   SQL probado contra PostgreSQL dentro de `BEGIN … ROLLBACK` (ambas ramas).
3. ~~**Tests de 403 por política**~~ — **HECHO:** `Integration/WritePolicyForbiddenTests.cs` (33 endpoints de escritura con
   `USUARIO_GENERAL`; BulkImport por multipart).
4. ~~**Tests de Inventory**~~ — **HECHO:** `Integration/InventoryFlowIntegrationTests.cs` (crear, escanear, repetido, sobrante,
   código inexistente, no encontrado con 409, cerrar, ajustes y sus reglas, auditoría).
5. ~~**Regla 13 en Tickets e Inventory**~~ — **HECHO:** los 12 comandos van en `ITransactionRunner`; los services ya no abren
   transacción.
6. ~~**Historial de un activo borrado da 404**~~ — **HECHO:** `GetAssetTimeline` comprueba la existencia con
   `IgnoreQueryFilters(["SoftDelete"])`: el historial del activo borrado también se ve.
7. ~~**403 sin cuerpo** en `[Authorize(Policy = …)]`~~ — **HECHO (bloque G):** `Common/Authorization/ProblemDetailsAuthorizationResultHandler.cs`
   responde 403 `application/problem+json` con "No tienes permiso para realizar esta acción." (detalle solo en el log);
   sin sesión, 401 como antes. Tests: `Integration/ForbiddenProblemDetailsTests.cs`.
8. ~~**MSB3030 en builds incrementales**~~ — **HECHO:** `Content Remove="tests/**"` y `tools/**` en `TecnmInventario.Api.csproj`
   (el Web SDK metía los `.json` de `tests/**/bin` como Content). No reproducido el aviso original.
