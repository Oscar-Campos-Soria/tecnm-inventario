using Mediator;

namespace TecnmInventario.Api.Features.Maintenance.CompleteMaintenance;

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
    string? IncidentSolution = null) : ICommand<CompleteMaintenanceResponse>;
