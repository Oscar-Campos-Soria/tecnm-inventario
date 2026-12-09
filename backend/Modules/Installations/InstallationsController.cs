using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Modules.Installations;

namespace TecnmInventario.Api.Modules.Installations;

[ApiController]
[Route("api/assets/{assetId:long}/software")]
[Authorize(Policy = "software.manage")]
public class InstallationsController : ControllerBase
{
    private readonly InstallationsService _service;

    public InstallationsController(InstallationsService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<GetAssetSoftwareResponse>>> GetAssetSoftware(
        long assetId, [FromQuery] bool includeHistory, CancellationToken cancellationToken)
        => Ok(await _service.GetAssetSoftwareAsync(new GetAssetSoftwareQuery(assetId, includeHistory), cancellationToken));

    public sealed record InstallSoftwareBody(long SoftwareId, string? VersionInstalled, DateTime? InstalledAt);

    [HttpPost]
    public async Task<ActionResult<InstallSoftwareResponse>> Install(
        long assetId, InstallSoftwareBody body, CancellationToken cancellationToken)
    {
        var result = await _service.InstallSoftwareAsync(new InstallSoftwareCommand(assetId, body.SoftwareId, body.VersionInstalled, body.InstalledAt),
            cancellationToken);
        return CreatedAtAction(nameof(GetAssetSoftware), new { assetId }, result);
    }

    [HttpPost("{assetSoftwareId:long}/uninstall")]
    public async Task<ActionResult<UninstallSoftwareResponse>> Uninstall(
        long assetId,
        long assetSoftwareId,
        [FromQuery] int expectedVersion,
        CancellationToken cancellationToken)
        => Ok(await _service.UninstallSoftwareAsync(new UninstallSoftwareCommand(assetId, assetSoftwareId, expectedVersion), cancellationToken));
}
