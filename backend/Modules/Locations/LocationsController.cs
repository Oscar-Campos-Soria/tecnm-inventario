using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Modules.Locations;

namespace TecnmInventario.Api.Modules.Locations;

[ApiController]
[Route("api/[controller]")]
// Leer: locations.view (todos los roles, selectores de ubicación).
// Escribir: locations.manage (ADMIN). Va por método: un [Authorize] de clase
// se sumaría (AND) al del método en vez de reemplazarlo.
public class LocationsController : ControllerBase
{
    private readonly LocationsService _service;

    public LocationsController(LocationsService service)
    {
        _service = service;
    }

    [HttpGet]
    [Authorize(Policy = "locations.view")]
    public async Task<ActionResult<IReadOnlyList<GetLocationsResponse>>> GetLocations(
        CancellationToken cancellationToken)
    {
        var result = await _service.GetLocationsAsync(new GetLocationsQuery(), cancellationToken);
        return Ok(result);
    }

    [HttpGet("{locationId:long}")]
    [Authorize(Policy = "locations.view")]
    public async Task<ActionResult<GetLocationByIdResponse>> GetLocationById(
        long locationId,
        CancellationToken cancellationToken)
    {
        var result = await _service.GetLocationByIdAsync(new GetLocationByIdQuery(locationId), cancellationToken);
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Policy = "locations.manage")]
    public async Task<ActionResult<CreateLocationResponse>> CreateLocation(
        CreateLocationCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _service.CreateLocationAsync(command, cancellationToken);
        return CreatedAtAction(nameof(GetLocationById), new { locationId = result.LocationId }, result);
    }

    public sealed record UpdateLocationBody(string Name, long LocationTypeId, long? ParentLocationId);

    [HttpPut("{locationId:long}")]
    [Authorize(Policy = "locations.manage")]
    public async Task<ActionResult<UpdateLocationResponse>> UpdateLocation(
        long locationId,
        [FromQuery] int expectedVersion,
        UpdateLocationBody body,
        CancellationToken cancellationToken)
    {
        var command = new UpdateLocationCommand(
            locationId, expectedVersion, body.Name, body.LocationTypeId, body.ParentLocationId);

        var result = await _service.UpdateLocationAsync(command, cancellationToken);
        return Ok(result);
    }

    [HttpDelete("{locationId:long}")]
    [Authorize(Policy = "locations.manage")]
    public async Task<ActionResult<DeleteLocationResponse>> DeleteLocation(
        long locationId,
        [FromQuery] int expectedVersion,
        CancellationToken cancellationToken)
    {
        var command = new DeleteLocationCommand(locationId, expectedVersion);
        var result = await _service.DeleteLocationAsync(command, cancellationToken);
        return Ok(result);
    }
}
