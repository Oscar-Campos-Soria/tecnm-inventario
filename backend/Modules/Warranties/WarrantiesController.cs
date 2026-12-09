using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Modules.Warranties;

namespace TecnmInventario.Api.Modules.Warranties;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "procurement.manage")]
public class WarrantiesController : ControllerBase
{
    private readonly WarrantiesService _service;

    public WarrantiesController(WarrantiesService service)
    {
        _service = service;
    }

    [HttpPost]
    public async Task<ActionResult<CreateAssetWarrantyResponse>> CreateAssetWarranty(
        CreateAssetWarrantyCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _service.CreateAssetWarrantyAsync(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpDelete("{warrantyId:long}")]
    public async Task<ActionResult<DeleteAssetWarrantyResponse>> DeleteAssetWarranty(
        long warrantyId,
        [FromQuery] int expectedVersion,
        CancellationToken cancellationToken)
    {
        var command = new DeleteAssetWarrantyCommand(warrantyId, expectedVersion);
        var result = await _service.DeleteAssetWarrantyAsync(command, cancellationToken);
        return Ok(result);
    }
}
