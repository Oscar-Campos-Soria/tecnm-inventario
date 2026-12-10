# Reglas de desarrollo backend

Complementa el [AGENTS.md](../AGENTS.md) raíz (reglas obligatorias, seguridad, soft delete) y la [arquitectura backend](../BACKEND_ARCHITECTURE.md).

## Patrones de diseño

- Organizar por vertical slice: cada módulo agrupa controller, service, DTOs, validadores y `specs/` en `Modules/<Feature>/`:
  `<F>Controller.cs`, `<F>Service.cs`, `<F>DTOs.cs`, `<F>Validators.cs` y `specs/<f>.spec.md`. Namespace plano `TecnmInventario.Api.Modules.<F>`.
- Controllers delgados: transporte HTTP, política `[Authorize(Policy = "<permiso>")]` y códigos de respuesta; solo llaman a services (el suyo y, si hace falta, el de otro módulo); sin lógica de negocio. No hay Mediator.
- Los services (`<F>Service`) concentran reglas y consultas. Se registran solos por convención en `Program.cs` (clase `<F>Service` dentro de `Modules.<F>`); no hace falta registrarlos a mano.
- Cada método público del service empieza con `await _validation.ValidateAsync(request, ct)` (`IValidationRunner`, FluentValidation) y, si escribe, envuelve el cuerpo en `_transactions.RunAsync(async () => { ... }, ct)` (`ITransactionRunner`). Los métodos que deciden según el activo gestionan su propia transacción con `AssetRowLock` (regla 19 del AGENTS raíz).
- Los records Command/Query/Response viven en `<F>DTOs.cs`; no se devuelven entidades EF Core.
- `Core/` solo para entidades compartidas; `Data/` para persistencia y configuración EF Core; `Common/` para lo transversal (auditoría, autorización, behaviors/runners, idempotencia).
- Alta cohesión por módulo; un módulo usa a otro inyectando su service, nunca sus clases internas de datos.

## Especificaciones y documentación

- Aplicar SDD: actualizar la spec antes de cambiar comportamiento o contratos. Las specs de módulo viven en `Modules/<F>/specs/`; las transversales (`deployment`, `health`) en [specs/](../specs/).
- Al preparar specs backend, verificar la disponibilidad de la skill `grilling` y priorizarla para aclarar decisiones de negocio o contratos; omitirla si el cambio es simple y claro. Si falta, informar y seguir la guía de [instalación y uso](../CONTRIBUTING.md#skill-grilling); aclarar de todos modos las decisiones pendientes.
- Reservar `AGENTS.md` para patrones y reglas de trabajo; no duplicar contratos funcionales ni inventarios.
- Consultar la [arquitectura backend](../BACKEND_ARCHITECTURE.md) y [docs/DESPLIEGUE.md](../docs/DESPLIEGUE.md) al modificar estructura, persistencia o despliegue.

## Implementación y persistencia

- C# y .NET 10; EF Core asíncrono y PostgreSQL. Sin Repository salvo necesidad real.
- Cero SQL en código (`FromSql*`, `ExecuteSql*`, `FOR UPDATE`). Usar LINQ asíncrono; consultas complejas y bloqueos mediante vistas y funciones SQL en `database.sql` (con su script idempotente en `scripts/`) mapeadas en EF Core (`v_asset_timeline_refs`, `lock_asset_row`, ...).
- Mutaciones: prevenir duplicados con `expectedVersion` (409), índices únicos y locks de fila; las acciones POST/PUT/PATCH/DELETE aceptan el header `Idempotency-Key` (`Common/Idempotency/IdempotencyFilter`, repite status y cuerpo 24 h; en curso devuelve 409).
- Cadena de conexión `ConnectionStrings:DefaultConnection` (variable `ConnectionStrings__DefaultConnection`) por user-secrets o entorno; nunca en Git.
- `database.sql` en la raíz es el esquema autoritativo; mantenerlo alineado con entidades y scripts.
- Base de datos en `snake_case`; identificadores, archivos y rutas en inglés. Textos al usuario en español de México; no devolver excepciones crudas (`ExceptionHandlingMiddleware`).
- Toda escritura de negocio deja su fila en `audit_log` dentro de la misma transacción.

## Validación

Desde `backend/`:

```bash
dotnet build TecnmInventario.Api.csproj
dotnet test tests/TecnmInventario.Api.Tests --filter "FullyQualifiedName!~.Integration.&FullyQualifiedName!~.Eval."
dotnet test tests/TecnmInventario.Api.Tests --filter "FullyQualifiedName~.Integration."   # requiere Docker
```

Verificar los criterios de aceptación de las specs afectadas.
