using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Common.Pagination;
using TecnmInventario.Api.Modules.History;

namespace TecnmInventario.Api.Modules.History;

/// <summary>Historial de auditoría (solo lectura; permiso history.view, solo ADMIN).</summary>
[ApiController]
[Route("api/history")]
[Authorize(Policy = "history.view")]
public class HistoryController : ControllerBase
{
    private readonly HistoryService _service;

    public HistoryController(HistoryService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<AuditLogItem>>> GetAuditLog(
        [FromQuery] PagedRequest pagination,
        [FromQuery] string? table,
        [FromQuery] long? recordId,
        [FromQuery] long? userId,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        CancellationToken cancellationToken)
        => Ok(await _service.GetAuditLogAsync(new GetAuditLogQuery(pagination.PageNumber, pagination.PageSize, table, recordId, userId, from, to), cancellationToken));

    [HttpGet("tables")]
    public async Task<ActionResult<IReadOnlyList<string>>> GetTables(CancellationToken cancellationToken)
        => Ok(await _service.GetAuditTablesAsync(new GetAuditTablesQuery(), cancellationToken));

    [HttpGet("assets/{assetId:long}")]
    public async Task<ActionResult<IReadOnlyList<AuditLogItem>>> GetAssetTimeline(long assetId, CancellationToken cancellationToken)
        => Ok(await _service.GetAssetTimelineAsync(new GetAssetTimelineQuery(assetId), cancellationToken));
}
