using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Modules.Catalogs;

namespace TecnmInventario.Api.Modules.Catalogs;

// Catálogos de solo lectura: basta con estar autenticado (sin permiso específico),
// porque cualquier formulario de la aplicación necesita llenar sus desplegables.
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class CatalogsController : ControllerBase
{
    private readonly CatalogsService _service;

    public CatalogsController(CatalogsService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<GetCatalogsResponse>> GetCatalogs(CancellationToken cancellationToken)
    {
        var result = await _service.GetCatalogsAsync(new GetCatalogsQuery(), cancellationToken);
        return Ok(result);
    }

    [HttpGet("manufacturers")]
    public async Task<ActionResult<IReadOnlyList<GetManufacturersResponse>>> GetManufacturers(
        CancellationToken cancellationToken)
    {
        var result = await _service.GetManufacturersAsync(new GetManufacturersQuery(), cancellationToken);
        return Ok(result);
    }

    [HttpGet("manufacturers/{manufacturerId:long}/models")]
    public async Task<ActionResult<IReadOnlyList<GetModelsByManufacturerResponse>>> GetModelsByManufacturer(
        long manufacturerId,
        [FromQuery] long? assetTypeId,
        CancellationToken cancellationToken)
    {
        var result = await _service.GetModelsByManufacturerAsync(new GetModelsByManufacturerQuery(manufacturerId, assetTypeId), cancellationToken);
        return Ok(result);
    }
}
