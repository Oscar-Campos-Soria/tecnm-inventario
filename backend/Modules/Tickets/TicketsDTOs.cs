using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Pagination;
using TecnmInventario.Api.Modules.History;

namespace TecnmInventario.Api.Modules.Tickets;

public sealed record AddTicketCommentCommand(
    long TicketId,
    string Body,
    bool IsInternal);

public sealed record AddTicketCommentResponse(
    long CommentId,
    long TicketId,
    bool IsInternal,
    DateTime CreatedAt,
    string TicketStatus,
    int TicketVersion);

public sealed record AssignTicketCommand(
    long TicketId,
    int ExpectedVersion,
    long AssignedToUserId);

public sealed record AssignTicketResponse(
    long TicketId,
    long AssignedToId,
    string AssignedToUsername,
    string Status,
    int Version);

public sealed record CreateTicketCommand(
    long CategoryId,
    long? PriorityId,
    string Title,
    string? Description,
    long? AssetId,
    long? LocationId);

public sealed record CreateTicketResponse(
    long TicketId,
    string Status,
    string PriorityCode,
    DateTime CreatedAt,
    int Version);

public sealed record GetTicketByIdQuery(long TicketId);

public sealed record TicketCommentItem(
    long CommentId,
    long AuthorId,
    string AuthorUsername,
    string AuthorName,
    string Body,
    bool IsInternal,
    DateTime CreatedAt);

public sealed record GetTicketByIdResponse(
    long TicketId,
    string Title,
    string? Description,
    string? Resolution,
    long CategoryId,
    string CategoryCode,
    string CategoryName,
    long PriorityId,
    string PriorityCode,
    string PriorityName,
    string Status,
    long RequesterId,
    string RequesterUsername,
    string RequesterName,
    long? AssignedTo,
    string? AssignedToUsername,
    string? AssignedToName,
    long? AssetId,
    string? AssetInventoryCode,
    long? LocationId,
    string? LocationName,
    long? IncidentId,
    string? IncidentStatusCode,
    string? IncidentStatusName,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? ResolvedAt,
    DateTime? ClosedAt,
    DateTime? AutoCloseAt,
    bool CanManage,
    IReadOnlyList<TicketCommentItem> Comments,
    int Version);

/// <summary>
/// Movimiento de tickets en [From, To) (UTC): recibidos, resueltos, cerrados y cancelados en ese lapso, más lo
/// pendiente ahora. Sin tickets.manage cuenta solo los propios (misma regla que GetTickets).
/// </summary>
public sealed record GetTicketStatsQuery(DateTime From, DateTime To);

public sealed record CodeCount(string Code, int Count);

/// <summary>
/// Created: creados en el lapso. Resolved/Closed: con resolved_at/closed_at en el lapso (pudieron crearse antes).
/// Cancelled: cancelados con última actualización en el lapso (no se guarda la fecha de cancelación).
/// AvgResolutionHours: de los resueltos en el lapso. OpenNow: pendientes hoy, sin importar cuándo se crearon.
/// </summary>
public sealed record GetTicketStatsResponse(
    DateTime From,
    DateTime To,
    int Created,
    int Resolved,
    int Closed,
    int Cancelled,
    int CreatedStillOpen,
    double? AvgResolutionHours,
    int OpenNow,
    IReadOnlyList<CodeCount> CreatedByPriority,
    IReadOnlyList<CodeCount> CreatedByCategory);

public sealed record GetTicketTimelineQuery(long TicketId);

/// <summary>Carga de trabajo pendiente por persona asignada (tickets e incidentes abiertos). Requiere tickets.manage.</summary>
public sealed record GetTicketWorkloadQuery;

/// <summary>OldestOpenAt: el ticket abierto más antiguo (antigüedad, no atraso: el sistema no tiene fechas límite).</summary>
public sealed record AssigneeWorkload(
    string Username,
    string FullName,
    int OpenTickets,
    int CriticalOpenTickets,
    int OpenIncidents,
    DateTime? OldestOpenTicketAt);

public sealed record GetTicketWorkloadResponse(
    IReadOnlyList<AssigneeWorkload> Assignees,
    int UnassignedOpenTickets,
    int UnassignedOpenIncidents);

public sealed record GetTicketsQuery(
    int PageNumber,
    int PageSize,
    string? Status,
    long? CategoryId,
    string? PriorityCode,
    long? AssignedTo,
    bool? Unassigned,
    bool? OnlyOpen,
    string? Search,
    // Creados desde esta fecha (UTC). Lo usa el asistente para "¿qué hay de nuevo?".
    DateTime? CreatedFrom = null);

public sealed record GetTicketsResponse(
    long TicketId,
    string Title,
    string CategoryCode,
    string CategoryName,
    string PriorityCode,
    string PriorityName,
    string Status,
    string RequesterUsername,
    string RequesterName,
    string? AssignedToUsername,
    string? AssetInventoryCode,
    long? IncidentId,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    int Version);

public sealed record LinkTicketIncidentCommand(
    long TicketId,
    int ExpectedVersion,
    long IncidentId);

public sealed record LinkTicketIncidentResponse(
    long TicketId,
    long IncidentId,
    long AssetId,
    int Version);

public sealed record ResolveTicketCommand(
    long TicketId,
    int ExpectedVersion,
    string Resolution);

public sealed record ResolveTicketResponse(
    long TicketId,
    string Status,
    DateTime ResolvedAt,
    DateTime AutoCloseAt,
    int Version);

public sealed record UpdateTicketPriorityCommand(
    long TicketId,
    int ExpectedVersion,
    long PriorityId);

public sealed record UpdateTicketPriorityResponse(
    long TicketId,
    string PriorityCode,
    int Version);

public sealed record UpdateTicketStatusCommand(
    long TicketId,
    int ExpectedVersion,
    string NewStatus,
    string? Reason);

public sealed record UpdateTicketStatusResponse(
    long TicketId,
    string PreviousStatus,
    string Status,
    int Version);
