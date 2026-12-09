# Migración Features + Mediator → Modules + Service (plantilla TecNM)

Rama: `chore/cumplir-plantilla-tecnm`. Sin commits ni push hasta que el responsable lo autorice. Los lotes se ejecutan **en secuencia en el mismo árbol** (no worktrees): 0 → A → B → C → D → E → F → G → Z. Cada lote deja `dotnet build` de API y tests en verde y sus tests pasando antes de terminar.

Objetivo: cumplir `BACKEND_ARCHITECTURE.md` y `backend/AGENTS.md` de RubenTecNM/TecNM_Project_Template: `Modules/<Feature>/` con `<F>Controller.cs` (thin), `<F>Service.cs` (fat), `<F>DTOs.cs`, `specs/`; cero SQL en código; idempotencia en mutaciones; `ConnectionStrings:DefaultConnection`.

## 0. Decisiones
- Records Command/Query/Response conservan su nombre; se mueven a `<F>DTOs.cs` y pierden `: ICommand<>`, `IQuery<>`, `ITransactionalCommand`. JSON sin cambios.
- Validators intactos, concatenados en `Modules/<F>/<F>Validators.cs`.
- `Shared/*.cs` de cada feature → raíz del módulo, mismo nombre de archivo.
- Un módulo = un controller actual (rutas HTTP sin cambios). 26 módulos: Acquisitions, Suppliers, Warranties (ex Procurement/*), Software (ex Software/Programs), Licenses, Installations (ex Software/Installations; clase `InstallationsController`), OperatingSystems (ex AssetOsController → `OperatingSystemsController`), InventorySessions (ex Inventory), Assets, Assistant, Auth, BulkImport, Catalogs, Cli, Components, Dashboard, Disposals, Documents, History, Incidents, Locations, Maintenance, Profile, Reports, Tickets, Users. (No usar `AssetSoftware`: choca con la entidad.)
- Namespace plano por módulo: `TecnmInventario.Api.Modules.<F>`.

## 1. Infraestructura compartida (lote 0)
En `Common/Behaviors/`:
```csharp
public interface IValidationRunner { Task ValidateAsync<T>(T message, CancellationToken ct); }
internal sealed class ValidationRunner(IServiceProvider sp) : IValidationRunner
// cuerpo = ValidationBehavior.Handle literal: GetServices<IValidator<T>>(), en serie, acumula, throw Common.Errors.ValidationException

public interface ITransactionRunner
{
    Task<T> RunAsync<T>(Func<Task<T>> work, CancellationToken ct, [CallerMemberName] string operation = "");
    Task RunAsync(Func<Task> work, CancellationToken ct, [CallerMemberName] string operation = "");
}
public sealed class TransactionRunner(TecnmInventarioDbContext, ITransactionScopeFactory, ITransactionHooks, ILogger<TransactionRunner>)
// cuerpo = TransactionBehavior.Handle literal sin chequeo de marca: HasActiveTransaction → work(); si no, execution strategy + begin/commit/rollback + hooks; logs con `operation`
```
- `work` no recibe token (el lambda captura el de afuera).
- `ITransactionalCommand` deja de ser marca: si el record la tenía, el service envuelve en `RunAsync`; si no, el cuerpo queda igual (los 21 comandos con `BeginTransactionAsync` propio no cambian). Se borra en Z.
- Se conservan `ITransactionHooks`, `TransactionHooks`, `ITransactionScope(Factory)`, `DbContextTransactionScopeFactory`.
- `PipelineRegistration.AddBusinessPipeline` registra `IValidationRunner` y `ITransactionRunner` scoped. Los behaviors siguen vivos hasta Z.
- `Program.cs` registra services por convención (ningún lote posterior toca Program.cs):
```csharp
foreach (var t in typeof(Program).Assembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false, Namespace: not null }
         && t.Namespace.StartsWith("TecnmInventario.Api.Modules.") && t.Name == t.Namespace[(t.Namespace.LastIndexOf('.') + 1)..] + "Service"))
    builder.Services.AddScoped(t);
```
Tareas del lote 0:
1. `git mv Features/* → Modules/<F>/` con el mapeo (se conservan subcarpetas por caso de uso). csproj: `EmbeddedResource Include="Modules\Assistant\Manual\*.md"`.
2. Reescritura de namespaces `Features.X(.Y)*` → `Modules.<F>` (más largo primero) en `namespace`, `using` y nombres calificados; alcance API + `tests/**` + `tools/**`.
3. `nameof(CentralLoginHandler)` → `"CentralLogin"` (Program.cs, CentralLoginHandler.cs, CentralSessionValidator.cs).
4. `GetConnectionString("Default")` → `"DefaultConnection"`; también `tests/.../Integration/ApiFactory.cs`, `tools/TecnmCli/Sandbox.cs`, `database/docker-compose.prod.yml`, `README.md`, `docs/DESPLIEGUE.md`, `backend/.env.example`, appsettings y cualquier otra referencia (grep).
5. Raw SQL (§4) e idempotencia (§5).
6. Tests de infraestructura: `ValidationBehaviorTests` → `ValidationRunnerTests`, `TransactionBehaviorTests` → `TransactionRunnerTests` (mismos casos), `Integration/ValidationBehaviorIntegrationTests` → `ValidationRunnerIntegrationTests`; en `TestSupport.cs`: `TestRunners.NoValidators` y `TestRunners.Inline` (`InlineTransactionRunner` = `work()` directo).
7. `dotnet build` + tests sin Docker en verde.

## 2. Receta por caso de uso (ej. Locations)
```
Modules/Locations/
  LocationsController.cs   // inyecta LocationsService; _mediator.Send(x, ct) → _service.CreateLocationAsync(x, ct)
  LocationsService.cs
  LocationsDTOs.cs
  LocationsValidators.cs
  LocationTree.cs
```
```csharp
public async Task<CreateLocationResponse> CreateLocationAsync(CreateLocationCommand command, CancellationToken cancellationToken)
{
    await _validation.ValidateAsync(command, cancellationToken);
    return await _transactions.RunAsync(async () => { /* cuerpo literal del Handle */ }, cancellationToken);
}
```
1. Un método público `<CasoDeUso>Async` por handler.
2. Todo método público (comandos y queries) empieza con `ValidateAsync` (paridad con el pipeline).
3. `RunAsync` solo si el record tenía `ITransactionalCommand`.
4. Constructor = unión de campos de los handlers (mismos nombres); helpers privados en choque → sufijo del caso de uso.
5. Borrar subcarpetas, `*Handler.cs`, archivos por caso de uso y `using Mediator;`.
6. Las 11 queries que usa el Assistant conservan `: IQuery<T>` hasta el lote G: GetAssetsQuery, GetAssetByIdQuery, GetAssetAssignmentsQuery, GetMyAssetsQuery, GetAssetTimelineQuery, GetIncidentsQuery, GetTicketsQuery, GetTicketWorkloadQuery, GetTicketStatsQuery, GetMaintenanceScheduleQuery, GetDashboardSummaryQuery. Si Mediator no compila un `Send` sin handler, conservar temporalmente su handler delegando al service y borrarlo en G.
7. Tests: `new XHandler(deps).Handle(cmd, ct)` → `new XService(deps, TestRunners.NoValidators, TestRunners.Inline).XAsync(cmd, ct)`.
8. `AiImportProcessor` (`new GetImportTemplateHandler`) → inyectar `BulkImportService`.

## 3. Lotes (cada lote solo toca `Modules/<sus F>/**` y sus tests)
| Lote | Módulos | Tests |
|---|---|---|
| A | Assets, Components, Locations, Catalogs, Disposals | AssetFlowsHarness, AssetMovementsAssignmentsTests, UpdateAssetHandlerTests, ComponentsTests, LocationsMapTests, PdfDocumentsTests, Integration/{UpdateAssetRealTriggerTests, UpdateAssetStatusPostgresTests, AssetMovementsAssignmentsIntegrationTests, EndAssetAssignmentPostgresTests, Fase4c3CatalogosExentosTests, MaintenanceIntegrationTests} |
| B | Acquisitions, Suppliers, Warranties, Incidents, History | AuditB2Tests, Integration/{IncidentAssetRaceTests, SecurityHousekeepingIntegrationTests} |
| C | Maintenance, InventorySessions | Integration/{MaintenanceQueryTests, InventoryFlowIntegrationTests, MaintenanceAndInventoryIntegrationTests} |
| D | Software, Licenses, Installations, OperatingSystems, Documents | AssetSoftwareTests, SoftwareLicensesTests, UploadDocumentAuditTests, Integration/{SoftwareLicensesIntegrationTests, AssetOsHistoryIntegrationTests, AssetDocumentsIntegrationTests} |
| E | Tickets, Dashboard, Reports, Users, Profile | Integration/{DashboardHistoryIntegrationTests, DashboardSummaryIntegrationTests, ReportsIntegrationTests} |
| F | Auth, Cli, BulkImport | CentralLoginTests, SecurityStartupExternalProvidersTests, BulkImportAiTests, Integration/{CentralLoginIntegrationTests, Fase53SesionTests, BulkImportIntegrationTests} |
| G | Assistant (+ quitar `IQuery<T>` de las 11 queries) | AssistantTests, TecsitoTests, Eval/**, Integration/AssistantToolsIntegrationTests; mixtos: AuditB1Tests, TicketsTests, SoftDeleteGuardianTests, Integration/{Fase4b1AssetSoftDeleteReproTests, Fase4c1SoftDeleteReproTests, SoftDeleteFiltersIntegrationTests, TransactionAtomicityTests} |

Lote G: `ToolContext(IMediator …)` → `ToolContext(IServiceProvider services, …)` con `public T Service<T>() where T : notnull => services.GetRequiredService<T>();`; `AssistantOrchestrator` inyecta `IServiceProvider`.

Lote Z: borrar `ValidationBehavior.cs`, `TransactionBehavior.cs`, `ITransactionalCommand.cs` y sus registros; quitar `AddMediator`/`using Mediator` de Program.cs y los paquetes `Mediator.*` del csproj y `Directory.Packages.props`; `PipelineRegistrationTests` prueba runners/hooks/factory scoped; mover `specs/<x>.spec.md` a `Modules/<F>/specs/` (procurement → Acquisitions con README puntero en Suppliers/Warranties; software → Software con punteros; bulk-import* → BulkImport; specs mínimas para Catalogs, Cli, Profile; actualizar enlaces); crear `backend/AGENTS.md` (adaptado de la plantilla, con `grilling`), mencionar `grilling` en `AGENTS.md` raíz, actualizar docs que nombran `Features/`. Final: `grep -rn "Mediator\|FromSql\|ExecuteSql\|FOR UPDATE\|Features\." --include=*.cs` sobre la API vacío (salvo SQL en database.sql/scripts).

## 4. Raw SQL → objetos de BD (lote 0)
En `database.sql` (sección nueva junto a `v_asset_summary`) y copia idempotente en `scripts/add-timeline-views-and-row-locks.sql` con su fila en `scripts/README.md` (y en el orden de ApplyScripts del CLI si aplica):
```sql
CREATE OR REPLACE VIEW v_asset_timeline_refs AS
SELECT audit_log_id, record_id::text AS asset_key FROM audit_log WHERE table_name = 'assets'
UNION ALL SELECT audit_log_id, new_data ->> 'AssetId' FROM audit_log WHERE new_data ->> 'AssetId' IS NOT NULL
UNION ALL SELECT audit_log_id, old_data ->> 'AssetId' FROM audit_log WHERE old_data ->> 'AssetId' IS NOT NULL
UNION ALL SELECT l.audit_log_id, aa.asset_id::text FROM audit_log l
          JOIN acquisition_assets aa ON aa.acquisition_id = l.record_id WHERE l.table_name = 'acquisitions';

CREATE OR REPLACE VIEW v_incident_timeline_refs AS
SELECT audit_log_id, record_id::text AS incident_key FROM audit_log WHERE table_name = 'incidents'
UNION ALL SELECT audit_log_id, new_data ->> 'IncidentId' FROM audit_log
          WHERE table_name <> 'incidents' AND new_data ->> 'IncidentId' IS NOT NULL;

CREATE OR REPLACE FUNCTION lock_asset_row(p_asset_id bigint)
RETURNS TABLE (asset_id bigint, asset_status_id bigint, asset_status_code text, version integer)
LANGUAGE sql VOLATILE AS $$
  SELECT a.asset_id, a.asset_status_id, s.code::text, a.version
  FROM inventario.assets a JOIN inventario.asset_statuses s ON s.asset_status_id = a.asset_status_id
  WHERE a.asset_id = p_asset_id FOR UPDATE OF a $$;
CREATE OR REPLACE FUNCTION lock_software_license(p_license_id bigint)
RETURNS TABLE (license_id bigint) LANGUAGE sql VOLATILE AS $$
  SELECT l.license_id FROM inventario.software_licenses l WHERE l.license_id = p_license_id FOR UPDATE $$;
```
**Verificar antes** las vistas contra el SQL real de `GetAssetTimelineHandler` y `GetIncidentTimelineHandler` (deben devolver exactamente las mismas filas) y las columnas que hoy devuelve `AssetRowLock`.
- EF: entidades keyless `AssetTimelineRef`, `IncidentTimelineRef` (`ToView(..., "inventario")`), `LockedAssetRowResult`, `LockedLicenseRow`; `HasDbFunction(...).HasName("lock_asset_row").HasSchema("inventario")`; `IQueryable<LockedAssetRowResult> LockAssetRow(long id) => FromExpression(() => LockAssetRow(id))`.
- `AssetRowLock.LockAsync/LockForCheckAsync` y `LicenseRules.LockAsync` conservan firma; por dentro `FirstOrDefaultAsync` sobre la función; `null` → `KeyNotFoundException`; se conservan los guards (`CurrentTransaction`, `IsRelational()`).
- Si la traducción quita el lock o no funciona, excepción documentada mínima con comentario `shortcut:`.

## 5. Idempotencia (lote 0)
Existe: `expectedVersion` + 409, índices únicos, locks de fila, logout idempotente. Falta en POST sin clave natural. Mínimo: `Common/Idempotency/IdempotencyFilter.cs`, `IAsyncActionFilter` global (`AddControllers(o => o.Filters.Add<IdempotencyFilter>())`) para POST/PUT/PATCH/DELETE con header `Idempotency-Key`; `IMemoryCache` con clave `userId:method:path:key`; en curso → 409 "La solicitud ya se está procesando."; terminada → repite status y cuerpo 24 h; `Idempotency-Key` en CORS `WithHeaders`. Comentario: `shortcut: caché en memoria, una sola réplica; pasar a tabla idempotency_keys si se escala`. Test mínimo del filtro. El frontend que envía el header queda para después.

## 6. Verificación
Desde `backend/`: `dotnet build TecnmInventario.Api.csproj`; `dotnet build tests/TecnmInventario.Api.Tests`; sin Docker `dotnet test tests/TecnmInventario.Api.Tests --filter "FullyQualifiedName!~.Integration.&FullyQualifiedName!~.Eval."`; con Docker (Docker Desktop está corriendo) los tests del lote con `--filter`. Lote Z: suite completa.

Riesgos: user-secrets locales con `ConnectionStrings:DefaultConnection`; despliegues existentes deben correr el script nuevo antes de la API; el Assistant falla en runtime entre la ola 1 y G (no desplegar entre lotes).

## Registro de avance
| Lote | Estado | Notas |
|---|---|---|
| 0 | hecho | 26 módulos movidos (git mv), namespaces planos. `ValidationRunner` público (tests no ven internals). `IdempotencyFilter` + `IdempotencyFilterTests`. Vistas/funciones en `database.sql` §16, `scripts/add-timeline-views-and-row-locks.sql`, README (orden CLI), `PostgresTestSupport.Scripts` y csproj de tests. `lock_asset_row` usa subconsulta para el código de estado (con JOIN, tras esperar el lock Postgres descartaba la fila y rompía las carreras: 404). `AssetRowLock.LockForCheckAsync` y `LicenseRules.LockAsync` NO lanzan sin fila (paridad con el `SELECT 1` previo); `LockAsync` sí lanza KeyNotFound. Test "comando sin marca no abre transacción" eliminado (no aplica al runner). `nameof(CentralLoginHandler)` también cambiado en `CentralLoginIntegrationTests`. `Features/` en AGENTS.md/docs queda para Z. Los handlers siguen intactos y Mediator vivo |
| A | hecho | Assets, Components, Locations, Catalogs, Disposals convertidos a Controller/Service/DTOs/Validators (+ helpers en raíz) con script de migración. `RunAsync` solo en CreateAsset, UpdateAsset, 5 de Components, Create/UpdateLocation. Puente temporal `Modules/Assets/AssetsQueryHandlers.cs` (GetAssets, GetAssetById, GetAssetAssignments, GetMyAssets → AssetsService) para el Assistant: borrar en G. `AssetsController` conserva `IMediator` solo para `GetWarrantiesByAssetQuery` (Warranties, lote B): quitar en B. Service de Assets usa `QuestPDF.Fluent.Document` calificado (choque con entidad `Document`). Tests tocados fuera del listado §3 por usar handlers de A: AuditB1Tests, TicketsTests, Fase4b1AssetSoftDeleteReproTests, Fase4c1SoftDeleteReproTests, SoftDeleteFiltersIntegrationTests, TransactionAtomicityTests (ahora usa `TransactionRunner` real en vez de `TransactionBehavior`), AssistantToolsIntegrationTests (registra `AssetsService`/`IAssetStatusChanger`/`IAuditLogService` por el puente; G lo rehace). Ctor de service = unión de deps + `IValidationRunner` + `ITransactionRunner`; tests pasan `null!` para deps no usadas. Verificado: build API/tests 0 errores, 308 tests sin Docker OK, integración 381 OK; 1 fallo ajeno (`Fase55DocumentosTests.Download_EnlaceSimbolico...`, Windows sin privilegio de symlink) |
| B | hecho | Acquisitions, Suppliers, Warranties, Incidents, History convertidos con `mig.py` (KEEP_IQUERY = GetIncidentsQuery, GetAssetTimelineQuery). `RunAsync` en CreateAcquisition, Create/UpdateSupplier, CreateAssetWarranty (contrastado con HEAD; el script falló en Acquisitions por regex y se corrigió a mano); Incidents sin RunAsync (BeginTransaction propio). Puentes temporales `Modules/Incidents/IncidentsQueryHandlers.cs` (GetIncidentsHandler) y `Modules/History/HistoryQueryHandlers.cs` (GetAssetTimelineHandler) para el Assistant: borrar en G. `AssetsController` ya sin `IMediator`: usa `WarrantiesService` e `IncidentsService` (GetIncidentsByAsset también iba por Mediator). `GetAuditTablesHandler` pasó de expresión a bloque para el script (mismo cuerpo). Helpers en raíz: `IncidentStatusTransitions`, `ActivityEvent`. Tests tocados: AuditB1Tests (Supplier), AuditB2Tests, IncidentAssetRaceTests, SecurityHousekeepingIntegrationTests, y por usar handlers de B: Fase4b1AssetSoftDeleteReproTests, Fase4c1SoftDeleteReproTests, SoftDeleteFiltersIntegrationTests. Ctor Incidents = (ctx, currentUser, audit, rolePermissions, assetStatusChanger, softDeleteAuditor, validation, tx); tests pasan `null!` en lo no usado. Verificado: build API/tests 0 errores, 308 sin Docker OK, integración 382 OK + 1 fallo ajeno (symlink Fase55) |
| C | hecho | Maintenance e InventorySessions convertidos con `mig.py` (KEEP_IQUERY = GetMaintenanceScheduleQuery). `RunAsync` solo en ScheduleMaintenance, UpdateMaintenance y los 6 comandos de Inventory (contrastado con HEAD); el resto de Maintenance (Cancel/Complete/Delete/Record/Start/StartDirect) con BeginTransaction propio, sin RunAsync. Helpers en raíz (`MaintenanceStartFlow`, `MaintenanceAssetRelease`, `MaintenanceStatusTransitions`, etc.). Puente temporal `Modules/Maintenance/MaintenanceQueryHandlers.cs` (`GetMaintenanceScheduleHandler` → MaintenanceService; Assistant): borrar en G; su ctor de 3 args (sin validación) lo usa `GetDashboardSummaryHandler`: borrar en E al inyectar `MaintenanceService`. Docs XML de clase de los handlers no se copian (solo cuerpos). Tests: InventoryFlowIntegrationTests, MaintenanceAndInventoryIntegrationTests, MaintenanceQueryTests (`MaintenanceService.BuildFilteredQuery/ApplyPaging`); el resto de tests de mantenimiento van por HTTP y no cambiaron. Verificado: build API/tests 0 errores, 308 sin Docker OK, integración 382 OK + 1 fallo ajeno (symlink Fase55) |
| D | hecho | Software, Licenses, Installations, OperatingSystems, Documents convertidos con `mig.py` sin ajustes manuales al script. `RunAsync` = records con `ITransactionalCommand` en HEAD: Software 3 (Create/Update/Delete), Licenses 5 (Assign/Create/Delete/EndAssignment/Update), Installations 2, OperatingSystems 1 (RegisterAssetOs), Documents 1 (UploadDocument). Helpers a la raíz (`LicenseRules`, `InstallationRules`, `SoftwareNames`, `UploadDocumentRequest`); Documents conserva intactos `DocumentAccessAuthorizer`, `DocumentAuthorizationMap`, `DocumentUploadSizeLimitAttribute`. `DocumentsService` ctor = (context, accessAuthorizer, softDeleteAuditor, fileStorage, logger, currentUser, hooks, auditLog, validation, transactions); tests pasan `null!` en lo no usado. Sin puentes IQuery (ninguna query de estos módulos va al Assistant). Tests: AssetSoftwareTests, SoftwareLicensesTests, UploadDocumentAuditTests y TransactionAtomicityTests (usan `TransactionRunner` real en vez de `TransactionBehavior`), Integration/{SoftwareLicenses,AssetOsHistory,AssetDocuments}IntegrationTests. Verificado: build API/tests 0 errores, 308 sin Docker OK, integración 382 OK + 1 fallo ajeno (symlink Fase55) |
| E | hecho | Tickets, Dashboard, Reports, Users, Profile convertidos con `mig.py` (KEEP_IQUERY = GetTickets/GetTicketWorkload/GetTicketStats/GetDashboardSummary). `RunAsync` en los 7 comandos de Tickets con `ITransactionalCommand` (AddComment, Assign, Create, LinkIncident, Resolve, UpdatePriority, UpdateStatus); el resto sin. Ajustes manuales: ctor de `TicketsService` recibe `IOptions<TicketOptions>` (el script perdía `options.Value` -> 500 en DI) y unifica `_rolePermissions`/`_permissions` en `_permissions`; `DashboardService` inyecta `MaintenanceService` (sin `IConfiguration`) y llama `GetMaintenanceScheduleAsync`; borrado el ctor de 3 args del puente de Maintenance. Helpers a la raíz (`TicketMail`, `TicketAccess`, `TicketStatusTransitions`, `TicketAutoCloser`, `TicketAutoCloseService` BackgroundService intacto, `TicketOptions`, `ReportRenderer`, `ReportTable`). Puentes temporales para el Assistant (borrar en G): `Modules/Tickets/TicketsQueryHandlers.cs` y `Modules/Dashboard/DashboardQueryHandlers.cs`. Tests: TicketsTests, DashboardHistory/Summary/ReportsIntegrationTests. Verificado: build API/tests 0 errores, 308 sin Docker OK, integración 382 OK + 1 fallo ajeno (symlink Fase55) |
| F | hecho | **Auditoría de ctors (HEAD vs services A-E):** escaneados los 129 `*Handler.cs` de HEAD; solo 7 ctors tenían lógica además de asignar campos: `GetAssistantStatus` (`_model = options.Value.Model`, lote G), 3 de Auth (F), `GetTicketById`/`ResolveTicket` (`options.Value`; Tickets ya corregido en E). Ningún otro handler de A-E tenía transformación ni renombre de campos: hallazgos nuevos en A-E = ninguno. Auth/Cli/BulkImport convertidos con `mig.py` (acepta ahora `ValueTask` sin `async`). Ajustes manuales: `AuthService` es `partial` (`[GeneratedRegex]`), ctor recibe `IOptions<AuthOptions>` y calcula `_options`, `_rotationGrace` y `_adminEmails` (lógica del ctor de Refresh), `GetProvidersAsync` devuelve el record directo, `LogoutAsync` devuelve `Task` (sin `Unit`); handlers de BulkImport en expresión/sin async pasados a bloque antes del script. `RunAsync` solo en CentralLogin, CreateCliCode y CommitImport (contrastado con HEAD); hooks post-commit de CentralLogin, `[EnableRateLimiting]`, `CentralSessionValidator`, `DevLoginControlStub` y cliente `"CentralLogin"` intactos. Logger de Auth ahora `ILogger<AuthService>` (categoría antes `...CentralLoginHandler`/`...RefreshSessionHandler`; sin filtros en appsettings). `AiImportProcessor` recibe `BulkImportService` y llama `GetImportTemplateAsync`. Helpers a la raíz de cada módulo (Shared/Ai aplanado). Tests: CentralLoginTests, CentralLoginIntegrationTests, SecurityStartupExternalProvidersTests, Fase53SesionTests, BulkImportIntegrationTests, BulkImportAiTests. Verificado: build API/tests 0 errores, 308 sin Docker OK, integración 382 OK + 1 fallo ajeno (symlink Fase55) |
| G | hecho | Assistant convertido a mano (sin `mig.py`): `AssistantController/Service/DTOs/Validators`; `AssistantService` es `partial` (`[GeneratedRegex]`), ctor = (ai, conversations, orchestrator, currentUser, cache, logger, context, permissions, `IOptions<AiOptions>` -> `_model`, validation); sin `RunAsync` (solo lee). `EndConversationAsync` devuelve `Task`. `Shared/*` aplanado a la raíz; `Manual/*.md` sigue embebido (csproj y `ManualIndex` ok). `ToolContext(IServiceProvider services, ...)` con `Service<T>()`; 19 `ctx.Mediator.Send` -> `ctx.Service<XService>().XAsync`; `AssistantOrchestrator` inyecta `IServiceProvider`. Borrados los 6 `*QueryHandlers.cs` y `: IQuery<T>`/`using Mediator` de las 11 queries. Mediator solo queda en `Common/Behaviors`, `Program.cs` y los tests de behaviors (`PipelineRegistrationTests`, `TransactionAtomicityTests` usan `ICommand<>`/`ITransactionalCommand`: reescribir en Z). Tests: AssistantTests, TecsitoTests, Integration/AssistantToolsIntegrationTests (`AddBusinessPipeline` + services reales; se conservan `AssetsService`, `IAssetStatusChanger`, `IAuditLogService` porque son deps reales de `AssetsService`). Verificado: build API/tests 0 errores, 308 sin Docker OK, integración 382 OK + 1 fallo ajeno (symlink Fase55) |
| Z | hecho | Borrados `ValidationBehavior`, `TransactionBehavior`, `ITransactionalCommand` y sus registros; sin `AddMediator`/`using Mediator` ni paquetes `Mediator.*` (csproj y `Directory.Packages.props`). `PipelineRegistrationTests` ahora prueba `IValidationRunner`, `ITransactionRunner`, `ITransactionHooks` y la factory scoped (+ resolución con `validateScopes`); `TransactionAtomicityTests` usa `TransactionRunner` real conservando los 7 casos. `MaintenanceService` unifica `_permissions`/`_rolePermissions` (ctor sin un parámetro; ajustado `DashboardSummaryIntegrationTests`). Specs movidas con `git mv` a `backend/Modules/<F>/specs/` (punteros README en Suppliers, Warranties, Licenses, Installations, OperatingSystems; specs nuevas de Catalogs, Cli, Profile basadas en el código); transversales (`deployment`, `health`, `alta-automatica...design`) en `specs/`; enlaces actualizados (docs, comentarios, contratos del frontend). Creado `backend/AGENTS.md`; `AGENTS.md` raíz con enlaces a backend/frontend AGENTS, `grilling` y reglas 13/14/19 sin Mediator; `CONTRIBUTING.md` con sección `#skill-grilling`; `BACKEND_ARCHITECTURE.md`, `README.md`, plans y odd/README actualizados. Grep final: solo comentarios sobre `FOR UPDATE` en `AssetRowLock` y SQL de prueba en tests de integración. Verificado: build API/tests 0 errores, 311 sin Docker OK, integración 382 OK + 1 fallo ajeno (symlink Fase55), publish Release OK, `docker build -t tecnm-api:migracion-test backend` OK (`latest` intacto), frontend build y check-layout OK |
