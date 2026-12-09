using TecnmInventario.Api.Common.Pagination;
using TecnmInventario.Api.Modules.History;

namespace TecnmInventario.Api.Modules.History;

public sealed record GetAssetTimelineQuery(long AssetId);

/// <param name="OldData">JSON del estado anterior (proyección explícita; sin secretos).</param>
/// <param name="NewData">JSON del estado nuevo.</param>
public sealed record AuditLogItem(
    long AuditLogId,
    string TableName,
    long RecordId,
    string Action,
    long? PerformedById,
    string? PerformedByUsername,
    DateTime PerformedAt,
    string? OldData,
    string? NewData);

public sealed record GetAuditLogQuery(
    int PageNumber,
    int PageSize,
    string? TableName,
    long? RecordId,
    long? UserId,
    DateTime? From,
    DateTime? To);

/// <summary>Tablas que aparecen en la bitácora (para el filtro de la pantalla).</summary>
public sealed record GetAuditTablesQuery();
