using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Common.Pagination;
using TecnmInventario.Api.Modules.Suppliers;

namespace TecnmInventario.Api.Modules.Suppliers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "procurement.manage")]
public class SuppliersController : ControllerBase
{
    private readonly SuppliersService _service;

    public SuppliersController(SuppliersService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<GetSuppliersResponse>>> GetSuppliers(
        [FromQuery] PagedRequest pagination,
        CancellationToken cancellationToken)
    {
        var query = new GetSuppliersQuery(pagination.PageNumber, pagination.PageSize);
        var result = await _service.GetSuppliersAsync(query, cancellationToken);
        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<CreateSupplierResponse>> CreateSupplier(
        CreateSupplierCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _service.CreateSupplierAsync(command, cancellationToken);
        return CreatedAtAction(nameof(GetSuppliers), new { }, result);
    }

    public sealed record UpdateSupplierBody(
        string Name, string? TaxId, string? ContactName,
        string? Email, string? Phone, string? Address, string? Notes);

    [HttpPut("{supplierId:long}")]
    public async Task<ActionResult<UpdateSupplierResponse>> UpdateSupplier(
        long supplierId,
        [FromQuery] int expectedVersion,
        UpdateSupplierBody body,
        CancellationToken cancellationToken)
    {
        var command = new UpdateSupplierCommand(
            supplierId, expectedVersion, body.Name, body.TaxId,
            body.ContactName, body.Email, body.Phone, body.Address, body.Notes);

        var result = await _service.UpdateSupplierAsync(command, cancellationToken);
        return Ok(result);
    }

    [HttpDelete("{supplierId:long}")]
    public async Task<ActionResult<DeleteSupplierResponse>> DeleteSupplier(
        long supplierId,
        [FromQuery] int expectedVersion,
        CancellationToken cancellationToken)
    {
        var command = new DeleteSupplierCommand(supplierId, expectedVersion);
        var result = await _service.DeleteSupplierAsync(command, cancellationToken);
        return Ok(result);
    }
}
