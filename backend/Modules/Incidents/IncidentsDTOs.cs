using TecnmInventario.Api.Common.Pagination;
using TecnmInventario.Api.Modules.History;

namespace TecnmInventario.Api.Modules.Incidents;

public sealed record AssignIncidentCommand(
    long IncidentId,
    int ExpectedVersion,
    long AssignedToUserId);

public sealed record AssignIncidentResponse(
    long IncidentId,
    long AssignedToId,
    string AssignedToUsername,
    int Version);

public sealed record CreateIncidentCommand(
    long AssetId,
    long IncidentTypeId,
    long IncidentPriorityId,
    string Title,
    string? Description);

public sealed record CreateIncidentResponse(
    long IncidentId,
    long AssetId,
    string IncidentStatusCode,
    string AssetStatusCode,
    DateTime ReportedAt,
    int Version);

public sealed record DeleteIncidentCommand(
    long IncidentId,
    int ExpectedVersion);

public sealed record DeleteIncidentResponse(long IncidentId, bool Deleted);

public sealed record GetIncidentByIdQuery(long IncidentId);

public sealed record GetIncidentByIdResponse(
    long IncidentId,
    long AssetId,
    string AssetInventoryCode,
    string AssetStatusCode,
    string Title,
    string? Description,
    string? Diagnosis,
    string? Solution,
    long IncidentTypeId,
    string TypeCode,
    string TypeName,
    long IncidentPriorityId,
    string PriorityCode,
    string PriorityName,
    string StatusCode,
    string StatusName,
    long ReportedById,
    string ReportedByUsername,
    string ReportedByName,
    long? AssignedToId,
    string? AssignedToUsername,
    string? AssignedToName,
    DateTime ReportedAt,
    DateTime? ResolvedAt,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    int Version);

public sealed record GetIncidentTimelineQuery(long IncidentId);

public sealed record GetIncidentsQuery(
    int PageNumber,
    int PageSize,
    long? AssetId,
    string? StatusCode,
    string? PriorityCode,
    long? IncidentTypeId,
    long? AssignedTo,
    bool? OnlyOpen,
    string? Search,
    // Reportados desde esta fecha (UTC). Lo usa el asistente para "¿qué hay de nuevo?".
    DateTime? ReportedFrom = null,
    // Incidentes de activos de este tipo (ej. todas las impresoras). Lo usa el asistente.
    long? AssetTypeId = null);

public sealed record GetIncidentsResponse(
    long IncidentId,
    long AssetId,
    string AssetInventoryCode,
    string Title,
    string TypeCode,
    string TypeName,
    string PriorityCode,
    string PriorityName,
    string StatusCode,
    string StatusName,
    string ReportedByUsername,
    string? AssignedToUsername,
    DateTime ReportedAt,
    DateTime? ResolvedAt,
    int Version);

public sealed record ResolveIncidentCommand(
    long IncidentId,
    int ExpectedVersion,
    string Solution,
    string? Diagnosis);

public sealed record ResolveIncidentResponse(
    long IncidentId,
    string IncidentStatusCode,
    string AssetStatusCode,
    bool AssetReleased,
    int OpenIncidentsRemaining,
    DateTime? ResolvedAt,
    int Version);

public sealed record UpdateIncidentStatusCommand(
    long IncidentId,
    int ExpectedVersion,
    string NewStatusCode,
    string? Reason);

public sealed record UpdateIncidentStatusResponse(
    long IncidentId,
    string IncidentStatusCode,
    string AssetStatusCode,
    int Version);
