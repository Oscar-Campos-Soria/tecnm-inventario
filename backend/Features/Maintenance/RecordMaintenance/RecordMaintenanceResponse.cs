namespace TecnmInventario.Api.Features.Maintenance.RecordMaintenance;

public sealed record RecordMaintenanceResponse(
    long MaintenanceRecordId,
    string Status,
    long AssetId,
    DateTime PerformedAt,
    int Version);
