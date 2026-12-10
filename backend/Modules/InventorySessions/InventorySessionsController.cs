using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Common.Pagination;
using TecnmInventario.Api.Modules.InventorySessions;

namespace TecnmInventario.Api.Modules.InventorySessions;

/// <summary>Levantamiento físico (backend/Modules/InventorySessions/specs/inventory.spec.md).</summary>
[ApiController]
[Route("api/inventory-sessions")]
[Authorize(Policy = "inventory.manage")]
public class InventorySessionsController : ControllerBase
{
    private readonly InventorySessionsService _service;

    public InventorySessionsController(InventorySessionsService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<InventorySessionSummary>>> GetSessions(
        [FromQuery] PagedRequest pagination, CancellationToken cancellationToken)
        => Ok(await _service.GetInventorySessionsAsync(new GetInventorySessionsQuery(pagination.PageNumber, pagination.PageSize), cancellationToken));

    [HttpGet("{sessionId:long}")]
    public async Task<ActionResult<InventorySessionDetail>> GetSession(
        long sessionId, [FromQuery] PagedRequest pagination, [FromQuery] string? status, CancellationToken cancellationToken)
        => Ok(await _service.GetInventorySessionByIdAsync(
            new GetInventorySessionByIdQuery(sessionId, pagination.PageNumber, pagination.PageSize, status), cancellationToken));

    [HttpPost]
    public async Task<ActionResult<CreateInventorySessionResponse>> CreateSession(
        CreateInventorySessionCommand command, CancellationToken cancellationToken)
        => StatusCode(StatusCodes.Status201Created, await _service.CreateInventorySessionAsync(command, cancellationToken));

    public sealed record ScanBody(string InventoryCode, long? LocationFoundId, string? Notes);

    [HttpPost("{sessionId:long}/scan")]
    public async Task<ActionResult<ScanInventoryAssetResponse>> Scan(
        long sessionId, ScanBody body, CancellationToken cancellationToken)
        => Ok(await _service.ScanInventoryAssetAsync(new ScanInventoryAssetCommand(sessionId, body.InventoryCode, body.LocationFoundId, body.Notes), cancellationToken));

    [HttpPost("{sessionId:long}/records/{recordId:long}/not-found")]
    public async Task<ActionResult<MarkInventoryRecordNotFoundResponse>> MarkNotFound(
        long sessionId, long recordId, [FromQuery] int expectedVersion, CancellationToken cancellationToken)
        => Ok(await _service.MarkInventoryRecordNotFoundAsync(new MarkInventoryRecordNotFoundCommand(sessionId, recordId, expectedVersion), cancellationToken));

    [HttpPost("{sessionId:long}/close")]
    public async Task<ActionResult<CloseInventorySessionResponse>> Close(
        long sessionId, [FromQuery] int expectedVersion, CancellationToken cancellationToken)
        => Ok(await _service.CloseInventorySessionAsync(new CloseInventorySessionCommand(sessionId, expectedVersion), cancellationToken));

    public sealed record CancelBody(string Reason);

    [HttpPost("{sessionId:long}/cancel")]
    public async Task<ActionResult<CancelInventorySessionResponse>> Cancel(
        long sessionId, [FromQuery] int expectedVersion, CancelBody body, CancellationToken cancellationToken)
        => Ok(await _service.CancelInventorySessionAsync(new CancelInventorySessionCommand(sessionId, expectedVersion, body.Reason), cancellationToken));

    public sealed record AdjustBody(string Adjustment, long? IncidentId);

    [HttpPut("{sessionId:long}/records/{recordId:long}/adjustment")]
    public async Task<ActionResult<AdjustInventoryRecordResponse>> Adjust(
        long sessionId, long recordId, [FromQuery] int expectedVersion, AdjustBody body, CancellationToken cancellationToken)
        => Ok(await _service.AdjustInventoryRecordAsync(new AdjustInventoryRecordCommand(sessionId, recordId, expectedVersion, body.Adjustment, body.IncidentId), cancellationToken));
}
