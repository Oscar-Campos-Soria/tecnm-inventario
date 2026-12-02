using Mediator;

namespace TecnmInventario.Api.Features.Dashboard.GetHistory;

/// <summary>Altas, bajas, incidentes y tickets por mes (hora del centro de México), del más viejo al actual.</summary>
public sealed record GetDashboardHistoryQuery(int Months = 12) : IQuery<GetDashboardHistoryResponse>;
