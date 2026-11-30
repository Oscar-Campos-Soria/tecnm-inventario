using Mediator;

namespace TecnmInventario.Api.Features.Maintenance.RecordMaintenance;

/// <summary>
/// Registro retroactivo de un mantenimiento YA realizado: nace COMPLETADO.
/// No cambia el estado del activo ni resuelve el incidente (solo lo vincula).
/// Gestiona su propia transacción (regla 19: decide con el activo bloqueado),
/// por eso NO es ITransactionalCommand.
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
    long? IncidentId) : ICommand<RecordMaintenanceResponse>;
