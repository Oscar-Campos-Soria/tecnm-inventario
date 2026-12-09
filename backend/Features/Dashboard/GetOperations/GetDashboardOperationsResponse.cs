namespace TecnmInventario.Api.Features.Dashboard.GetOperations;

public sealed record GetDashboardOperationsResponse(
    int OpenTickets,
    int UnassignedTickets,
    int CreatedToday,
    int CreatedThisWeek,
    /// <summary>Horas promedio de creación a resolución de lo resuelto en la ventana; null si no hubo.</summary>
    double? AvgResolutionHours,
    IReadOnlyList<TicketCount> TicketsByStatus,
    IReadOnlyList<TicketCount> OpenTicketsByPriority,
    IReadOnlyList<TicketDay> Trend,
    IReadOnlyList<OldestTicket> OldestOpen,
    int WarrantiesExpiring,
    IReadOnlyList<UpcomingMaintenance> UpcomingMaintenance,
    int TrendDays,
    int WarrantyDays,
    int MaintenanceDays,
    DateTime GeneratedAt);

public sealed record TicketCount(string Code, string Name, int Count);

/// <param name="Date">"YYYY-MM-DD" en hora de México.</param>
public sealed record TicketDay(string Date, int Created, int Closed);

public sealed record OldestTicket(
    long TicketId, string Title, string Status, string PriorityCode, string PriorityName,
    string? AssignedTo, DateTime CreatedAt);

public sealed record UpcomingMaintenance(
    long MaintenanceRecordId, long AssetId, string InventoryCode, string TypeName, DateTime ScheduledAt);
