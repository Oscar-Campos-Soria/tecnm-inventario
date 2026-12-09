using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Pagination;
using TecnmInventario.Api.Modules.Maintenance;

namespace TecnmInventario.Api.Modules.Maintenance;

/// <summary>Cancela un mantenimiento PROGRAMADO o EN_CURSO. Transacción propia (regla 19).</summary>
public sealed record CancelMaintenanceCommand(
    long MaintenanceRecordId,
    int ExpectedVersion,
    string Reason);

public sealed record CancelMaintenanceResponse(
    long MaintenanceRecordId,
    string Status,
    long AssetId,
    string AssetStatusCode,
    bool Released,
    int OpenIncidents,
    DateTime CancelledAt,
    int Version);

/// <summary>Cierra un mantenimiento EN_CURSO. Transacción propia (regla 19).</summary>
/// <param name="ResolveIncident">Correctivo ligado a un incidente: lo resuelve en la misma transacción.</param>
/// <param name="IncidentSolution">Solución del incidente; obligatoria con <paramref name="ResolveIncident"/>.</param>
public sealed record CompleteMaintenanceCommand(
    long MaintenanceRecordId,
    int ExpectedVersion,
    string? Description,
    string? PartsUsed,
    decimal? Cost,
    DateTime? NextMaintenanceAt,
    bool ResolveIncident = false,
    string? IncidentSolution = null);

public sealed record CompleteMaintenanceResponse(
    long MaintenanceRecordId,
    string Status,
    long AssetId,
    string AssetStatusCode,
    bool Released,
    int OpenIncidents,
    DateTime PerformedAt,
    int Version,
    long? ResolvedIncidentId = null);

/// <summary>
/// Baja lógica de un registro creado por error (regla 20). ISoftDeleteAuditor gestiona
/// su propia transacción y la auditoría DELETE: NO envuelve en RunAsync.
/// </summary>
public sealed record DeleteMaintenanceCommand(long MaintenanceRecordId, int ExpectedVersion);

public sealed record DeleteMaintenanceResponse(long MaintenanceRecordId, bool Deleted);

public sealed record GetMaintenanceByIdQuery(long MaintenanceRecordId);

public sealed record MaintenanceStatusRef(string Code, string Name);

public sealed record MaintenanceIncidentRef(long Id, string Status, string Title);

/// <summary>Detalle: todo lo del ítem del listado más los campos del cierre. Sin correos.</summary>
public sealed record GetMaintenanceByIdResponse(
    long MaintenanceRecordId,
    string Status,
    long AssetId,
    string AssetInventoryCode,
    string? AssetHostname,
    bool AssetIsDeleted,
    string MaintenanceTypeCode,
    string MaintenanceTypeName,
    MaintenanceUserRef? PerformedBy,
    DateTime? ScheduledAt,
    DateTime? StartedAt,
    DateTime? PerformedAt,
    DateTime? NextMaintenanceAt,
    long? IncidentId,
    int Version,
    string? Description,
    string? PartsUsed,
    decimal? Cost,
    MaintenanceStatusRef? StatusBefore,
    MaintenanceStatusRef? StatusAfter,
    MaintenanceIncidentRef? Incident,
    DateTime? CancelledAt,
    string? CancellationReason,
    DateTime CreatedAt,
    MaintenanceUserRef? CreatedBy);

/// <param name="Days">Ventana en días (1-365). Null = Maintenance:ScheduleWindowDays.</param>
public sealed record GetMaintenanceScheduleQuery(int? Days);

public sealed record MaintenanceScheduleCounts(int Overdue, int Upcoming, int DueWithoutSchedule);

/// <summary>Calendario de mantenimiento. Todas las fechas en UTC.</summary>
public sealed record GetMaintenanceScheduleResponse(
    DateTime GeneratedAt,
    int WindowDays,
    IReadOnlyList<MaintenanceListItem> Overdue,
    IReadOnlyList<MaintenanceListItem> Upcoming,
    IReadOnlyList<MaintenanceListItem> DueWithoutSchedule,
    MaintenanceScheduleCounts Counts);

public sealed record GetMaintenanceTechniciansQuery;

public sealed record MaintenanceTechnicianResponse(long Id, string FullName);

/// <param name="Status">Lista de estados (p. ej. ?status=PROGRAMADO&amp;status=EN_CURSO).</param>
/// <param name="From">Inicio inclusivo sobre la fecha de referencia.</param>
/// <param name="To">Fin inclusivo sobre la fecha de referencia.</param>
/// <param name="OnlyOpen">PROGRAMADO + EN_CURSO.</param>
public sealed record GetMaintenanceQuery(
    int PageNumber,
    int PageSize,
    long? AssetId,
    string[]? Status,
    long? MaintenanceTypeId,
    long? PerformedBy,
    DateTime? From,
    DateTime? To,
    string? Search,
    bool? OnlyOpen);

/// <summary>
/// Registro retroactivo de un mantenimiento YA realizado: nace COMPLETADO.
/// No cambia el estado del activo ni resuelve el incidente (solo lo vincula).
/// Gestiona su propia transacción (regla 19: decide con el activo bloqueado),
/// por eso NO envuelve en RunAsync.
/// </summary>
public sealed record RecordMaintenanceCommand(
    long AssetId,
    long MaintenanceTypeId,
    DateTime? PerformedAt,
    DateTime? StartedAt,
    string? Description,
    string? PartsUsed,
    decimal? Cost,
    DateTime? NextMaintenanceAt,
    long? PerformedBy,
    long? IncidentId);

public sealed record RecordMaintenanceResponse(
    long MaintenanceRecordId,
    string Status,
    long AssetId,
    DateTime PerformedAt,
    int Version);

/// <summary>Programa un mantenimiento (queda PROGRAMADO; no cambia el activo).</summary>
public sealed record ScheduleMaintenanceCommand(
    long AssetId,
    long MaintenanceTypeId,
    DateTime? ScheduledAt,
    long? PerformedBy,
    string? Description);

public sealed record ScheduleMaintenanceResponse(
    long MaintenanceRecordId,
    string Status,
    long AssetId,
    string AssetStatusCode,
    DateTime ScheduledAt,
    int Version);

/// <summary>
/// Inicia un mantenimiento sin haberlo programado: el registro nace EN_CURSO.
/// Gestiona su propia transacción (regla 19): NO envuelve en RunAsync.
/// </summary>
public sealed record StartDirectMaintenanceCommand(
    long AssetId,
    long MaintenanceTypeId,
    long? PerformedBy,
    string? Description,
    long? IncidentId);

public sealed record StartDirectMaintenanceResponse(
    long MaintenanceRecordId,
    string Status,
    long AssetId,
    string AssetStatusCode,
    DateTime StartedAt,
    int Version);

/// <summary>
/// Inicia un mantenimiento PROGRAMADO. Gestiona su propia transacción (regla 19),
/// por eso NO envuelve en RunAsync.
/// </summary>
public sealed record StartMaintenanceCommand(
    long MaintenanceRecordId,
    int ExpectedVersion,
    long? IncidentId);

public sealed record StartMaintenanceResponse(
    long MaintenanceRecordId,
    string Status,
    long AssetId,
    string AssetStatusCode,
    DateTime StartedAt,
    int Version);

/// <summary>
/// Edita un mantenimiento PROGRAMADO (scheduledAt, maintenanceTypeId, performedBy,
/// description) o EN_CURSO (performedBy, description). El body es el estado deseado
/// de los campos editables: performedBy y description null/omitidos los LIMPIAN;
/// scheduledAt y maintenanceTypeId omitidos significan "sin cambio" (son obligatorios
/// en BD). Un campo no editable en el estado actual con un valor distinto es 400.
/// Solo toca el registro (sin AssetRowLock): ver el comentario del handler.
/// </summary>
public sealed record UpdateMaintenanceCommand(
    long MaintenanceRecordId,
    int ExpectedVersion,
    DateTime? ScheduledAt,
    long? MaintenanceTypeId,
    long? PerformedBy,
    string? Description);

public sealed record UpdateMaintenanceResponse(long MaintenanceRecordId, string Status, int Version);
