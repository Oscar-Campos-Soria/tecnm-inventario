using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Modules.Dashboard;

namespace TecnmInventario.Api.Modules.Dashboard;

[ApiController]
[Route("api/dashboard")]
[Authorize(Policy = "dashboard.view")]
public class DashboardController : ControllerBase
{
    private readonly DashboardService _service;

    public DashboardController(DashboardService service)
    {
        _service = service;
    }

    [HttpGet("summary")]
    public async Task<ActionResult<GetDashboardSummaryResponse>> GetSummary(CancellationToken cancellationToken)
        => Ok(await _service.GetDashboardSummaryAsync(new GetDashboardSummaryQuery(), cancellationToken));

    // Gráficas del panel: serie mensual (1 a 24 meses, por omisión 12).
    [HttpGet("history")]
    public async Task<ActionResult<GetDashboardHistoryResponse>> GetHistory(
        [FromQuery] int months = 12, CancellationToken cancellationToken = default)
        => Ok(await _service.GetDashboardHistoryAsync(new GetDashboardHistoryQuery(months), cancellationToken));

    // Panel operativo de ADMIN: tickets, garantías y mantenimientos próximos.
    [HttpGet("operations")]
    public async Task<ActionResult<GetDashboardOperationsResponse>> GetOperations(CancellationToken cancellationToken)
        => Ok(await _service.GetDashboardOperationsAsync(new GetDashboardOperationsQuery(), cancellationToken));
}
