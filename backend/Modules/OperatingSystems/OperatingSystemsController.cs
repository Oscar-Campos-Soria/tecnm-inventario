using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Modules.OperatingSystems;

namespace TecnmInventario.Api.Modules.OperatingSystems;

[ApiController]
[Route("api/assets/{assetId:long}/os")]
[Authorize(Policy = "software.manage")]
public class OperatingSystemsController : ControllerBase
{
    private readonly OperatingSystemsService _service;

    public OperatingSystemsController(OperatingSystemsService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<GetAssetOsResponse>>> Get(
        long assetId, [FromQuery] bool includeHistory, CancellationToken cancellationToken)
        => Ok(await _service.GetAssetOsAsync(new GetAssetOsQuery(assetId, includeHistory), cancellationToken));

    public sealed record RegisterAssetOsBody(string OsName, string? OsVersion, DateTime? InstalledAt);

    [HttpPost]
    public async Task<ActionResult<RegisterAssetOsResponse>> Register(
        long assetId, RegisterAssetOsBody body, CancellationToken cancellationToken)
    {
        var result = await _service.RegisterAssetOsAsync(new RegisterAssetOsCommand(assetId, body.OsName, body.OsVersion, body.InstalledAt), cancellationToken);
        return CreatedAtAction(nameof(Get), new { assetId }, result);
    }
}
