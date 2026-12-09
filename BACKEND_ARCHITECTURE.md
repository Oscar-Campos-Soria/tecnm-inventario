# Arquitectura Backend — TecNM Assets Management

API REST construida con **C# / .NET 10**, **ASP.NET Core Web API**, **EF Core** sobre **PostgreSQL**, organizada en **Vertical Slice Architecture** (una carpeta por módulo: Controller + Service + DTOs + Validators + specs) dentro de un único proyecto web.

## Estructura de carpetas

```text
backend/
├── Core/
│   ├── Entities/            # Entidades EF Core (database-first) + vistas V*
│   │   └── Extensions/      # Extensiones de entidades (soft-deletable)
│   └── Contracts/           # Interfaces de dominio (ISoftDeletable)
├── Data/
│   ├── TecnmInventarioDbContext.cs        # DbContext + mapeo
│   └── TecnmInventarioDbContext.Custom.cs # Configuración adicional
├── Modules/                 # Vertical Slice: un módulo por controller (namespace plano Modules.<F>)
│   ├── Acquisitions/ Suppliers/ Warranties/          # Compras, proveedores, garantías
│   ├── Assets/ Components/ Locations/ Disposals/     # Activos, hardware interno, ubicaciones, bajas
│   ├── Software/ Licenses/ Installations/ OperatingSystems/
│   ├── Incidents/ Maintenance/ InventorySessions/ Tickets/
│   ├── Documents/ History/ Reports/ Dashboard/ BulkImport/
│   ├── Catalogs/ Users/ Profile/ Auth/ Cli/ Assistant/
│   └── <F>/                 # <F>Controller · <F>Service · <F>DTOs · <F>Validators · specs/
├── Common/                  # Cross-cutting (ver abajo)
├── Properties/launchSettings.json
├── tests/TecnmInventario.Api.Tests/
├── tools/PasswordHasher/    # Utilidad BCrypt para sembrar usuarios
├── .env.example
├── appsettings.json / appsettings.Development.json
├── Program.cs
├── TecnmInventario.Api.csproj
└── Directory.Packages.props # Central Package Management
```

## Patrón por módulo (Vertical Slice)

Cada módulo es una carpeta con todo lo suyo, sin capas compartidas entre módulos:

```text
Modules/Locations/
├── LocationsController.cs   # Delgado: HTTP -> service
├── LocationsService.cs      # Reglas de negocio + acceso a datos (un método público por caso de uso)
├── LocationsDTOs.cs         # Records Command / Query / Response
├── LocationsValidators.cs   # FluentValidation
├── LocationTree.cs          # Helpers propios del módulo
└── specs/locations.spec.md  # Especificación del módulo
```

- Los **controllers** solo traducen HTTP -> `<F>Service`; no hay Mediator ni MediatR.
- Los **services** se registran por convención en `Program.cs` (clase `<F>Service` dentro de `Modules.<F>`).
- **Validación:** cada método público empieza con `IValidationRunner.ValidateAsync` (FluentValidation; acumula errores).
- **Transacción:** las escrituras van en `ITransactionRunner.RunAsync` (execution strategy + commit/rollback + `ITransactionHooks`). Los flujos que bloquean el activo primero abren su propia transacción (`AssetRowLock`).
- **Cero SQL en código:** timelines y bloqueos de fila usan vistas y funciones de `database.sql` (`v_asset_timeline_refs`, `v_incident_timeline_refs`, `lock_asset_row`, `lock_software_license`) mapeadas en EF Core.
- **Idempotencia:** `IdempotencyFilter` (global) repite status y cuerpo 24 h para peticiones con el header `Idempotency-Key`; además `expectedVersion` (409) e índices únicos.
- **Specs:** `Modules/<F>/specs/`; las transversales (`deployment`, `health`) en `specs/`.

## Common/ (cross-cutting)

| Carpeta | Responsabilidad |
| --- | --- |
| `Authorization` | `PermissionPolicyProvider`, `RolePermissionService`, handler de autorización |
| `Security` | Sesión, cookies y JWT (`IJwtTokenGenerator`) |
| `Audit` | `AuditLogService` (tabla `audit_logs`, inmutable) |
| `Deletion` | `ISoftDeleteAuditor` — borrado lógico auditado |
| `Middleware` | Manejo global de excepciones |
| `Pagination` | `PagedRequest` / `PagedResult<T>` |
| `Storage` | `IFileStorageService` (disco local para documentos) |
| `Behaviors` | `IValidationRunner`, `ITransactionRunner`, hooks y fábrica de transacciones |
| `Idempotency` | `IdempotencyFilter` (header `Idempotency-Key`) |
| `Domain` / `Errors` | Reglas y errores compartidos |

## Seguridad y autorización

- **JWT Bearer** (clave simétrica; `Jwt:Secret`, `Jwt:Issuer`, `Jwt:Audience` en **user-secrets**, nunca en appsettings).
- **RBAC dinámico:** `Role` ↔ `Permission` (n:m). Las políticas se resuelven por código de permiso (`assets.view`, `incidents.create`, …) mediante `PermissionPolicyProvider` + `PermissionAuthorizationHandler`.
- Política de fallback: todo endpoint requiere autenticación (`FallbackPolicy`).
- El usuario actual se inyecta vía `ICurrentUserService` (de `HttpContext`).

## Persistencia (Database-First)

- Esquema autoritativo: `database.sql` (raíz) + seeds en `scripts/`. Cadena de conexión: `ConnectionStrings:DefaultConnection`.
- EF Core con `Npgsql.EntityFrameworkCore.PostgreSQL`; el modelo refleja el esquema existente (incluidas vistas `v_asset_summary`, `v_location_equipment_summary`, `v_asset_timeline_refs`, `v_incident_timeline_refs` y funciones `lock_asset_row`, `lock_software_license`).
- Auditoría: campos `CreatedAt/By`, `UpdatedAt/By`, `Version` (concurrencia) y `IsDeleted/DeletedAt/DeletedBy` (soft-delete) en tablas transaccionales.

## Convenciones

- Namespaces: `TecnmInventario.Api.{Core,Data,Common}.…` y `TecnmInventario.Api.Modules.<F>` (plano por módulo)
- Nombres de permisos: `<modulo>.<accion>` (`view`, `create`, `update`, `delete`).
- Errores: `ExceptionHandlingMiddleware` devuelve respuestas de problema consistentes.
- Documentos subidos: `backend/storage/documents/` (ignorado por git, solo `.gitkeep`).

## Comandos

```bash
cd backend
dotnet build
dotnet run --project TecnmInventario.Api.csproj
dotnet test tests/TecnmInventario.Api.Tests
```
