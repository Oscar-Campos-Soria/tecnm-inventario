using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Common.Pagination;
using TecnmInventario.Api.Modules.Software;

namespace TecnmInventario.Api.Modules.Software;

[ApiController]
[Route("api/software")]
[Authorize(Policy = "software.manage")]
public class SoftwareController : ControllerBase
{
    private readonly SoftwareService _service;

    public SoftwareController(SoftwareService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<GetSoftwareResponse>>> GetSoftware(
        [FromQuery] PagedRequest pagination,
        [FromQuery] string? search,
        [FromQuery] long? softwareTypeId,
        CancellationToken cancellationToken)
    {
        var query = new GetSoftwareQuery(pagination.PageNumber, pagination.PageSize, search, softwareTypeId);
        return Ok(await _service.GetSoftwareAsync(query, cancellationToken));
    }

    [HttpPost]
    public async Task<ActionResult<CreateSoftwareResponse>> CreateSoftware(
        CreateSoftwareCommand command, CancellationToken cancellationToken)
    {
        var result = await _service.CreateSoftwareAsync(command, cancellationToken);
        return CreatedAtAction(nameof(GetSoftware), new { }, result);
    }

    public sealed record UpdateSoftwareBody(string Name, string? Vendor, long? SoftwareTypeId);

    [HttpPut("{softwareId:long}")]
    public async Task<ActionResult<UpdateSoftwareResponse>> UpdateSoftware(
        long softwareId,
        [FromQuery] int expectedVersion,
        UpdateSoftwareBody body,
        CancellationToken cancellationToken)
    {
        var command = new UpdateSoftwareCommand(softwareId, expectedVersion, body.Name, body.Vendor, body.SoftwareTypeId);
        return Ok(await _service.UpdateSoftwareAsync(command, cancellationToken));
    }

    [HttpDelete("{softwareId:long}")]
    public async Task<ActionResult<DeleteSoftwareResponse>> DeleteSoftware(
        long softwareId,
        [FromQuery] int expectedVersion,
        CancellationToken cancellationToken)
        => Ok(await _service.DeleteSoftwareAsync(new DeleteSoftwareCommand(softwareId, expectedVersion), cancellationToken));
}
