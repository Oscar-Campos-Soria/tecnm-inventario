using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Modules.Reports;

namespace TecnmInventario.Api.Modules.Reports;

[ApiController]
[Route("api/reports")]
[Authorize(Policy = "reports.view")]
public class ReportsController : ControllerBase
{
    private readonly ReportsService _service;

    public ReportsController(ReportsService service)
    {
        _service = service;
    }

    // GET /api/reports/assets?format=xlsx&status=ASIGNADO
    [HttpGet("{report}")]
    public async Task<IActionResult> Get(
        string report,
        [FromQuery] string format = "xlsx",
        [FromQuery] string? status = null,
        [FromQuery] long? assetTypeId = null,
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        CancellationToken cancellationToken = default)
    {
        var file = await _service.GetReportAsync(new GetReportQuery(report, format.ToLowerInvariant(), status, assetTypeId, from, to), cancellationToken);
        return File(file.Content, file.ContentType, file.FileName);
    }
}
