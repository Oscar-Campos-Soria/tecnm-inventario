using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Features.Dashboard.GetHistory;
using TecnmInventario.Api.Features.Dashboard.GetOperations;
using TecnmInventario.Api.Features.Dashboard.GetSummary;

namespace TecnmInventario.Api.Features.Dashboard;

[ApiController]
[Route("api/dashboard")]
[Authorize(Policy = "dashboard.view")]
public class DashboardController : ControllerBase
{
    private readonly IMediator _mediator;

    public DashboardController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("summary")]
    public async Task<ActionResult<GetDashboardSummaryResponse>> GetSummary(CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new GetDashboardSummaryQuery(), cancellationToken));

    // Gráficas del panel: serie mensual (1 a 24 meses, por omisión 12).
    [HttpGet("history")]
    public async Task<ActionResult<GetDashboardHistoryResponse>> GetHistory(
        [FromQuery] int months = 12, CancellationToken cancellationToken = default)
        => Ok(await _mediator.Send(new GetDashboardHistoryQuery(months), cancellationToken));

    // Panel operativo de ADMIN: tickets, garantías y mantenimientos próximos.
    [HttpGet("operations")]
    public async Task<ActionResult<GetDashboardOperationsResponse>> GetOperations(CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new GetDashboardOperationsQuery(), cancellationToken));
}
