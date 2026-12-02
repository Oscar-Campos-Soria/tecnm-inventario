using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Features.Software.OperatingSystems.GetAssetOs;
using TecnmInventario.Api.Features.Software.OperatingSystems.RegisterAssetOs;

namespace TecnmInventario.Api.Features.Software.OperatingSystems;

[ApiController]
[Route("api/assets/{assetId:long}/os")]
[Authorize(Policy = "software.manage")]
public class AssetOsController : ControllerBase
{
    private readonly IMediator _mediator;

    public AssetOsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<GetAssetOsResponse>>> Get(
        long assetId, [FromQuery] bool includeHistory, CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new GetAssetOsQuery(assetId, includeHistory), cancellationToken));

    public sealed record RegisterAssetOsBody(string OsName, string? OsVersion, DateTime? InstalledAt);

    [HttpPost]
    public async Task<ActionResult<RegisterAssetOsResponse>> Register(
        long assetId, RegisterAssetOsBody body, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(
            new RegisterAssetOsCommand(assetId, body.OsName, body.OsVersion, body.InstalledAt), cancellationToken);
        return CreatedAtAction(nameof(Get), new { assetId }, result);
    }
}
