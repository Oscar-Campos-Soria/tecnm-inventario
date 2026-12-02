namespace TecnmInventario.Api.Features.Dashboard.GetHistory;

public sealed record GetDashboardHistoryResponse(IReadOnlyList<DashboardMonth> Months);

/// <param name="Month">"YYYY-MM".</param>
public sealed record DashboardMonth(
    string Month, int AssetsCreated, int AssetsDisposed, int IncidentsReported, int TicketsCreated);
