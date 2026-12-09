using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Common.Pagination;
using TecnmInventario.Api.Modules.Licenses;

namespace TecnmInventario.Api.Modules.Licenses;

[ApiController]
[Route("api/software/licenses")]
[Authorize(Policy = "software.manage")]
public class LicensesController : ControllerBase
{
    private readonly LicensesService _service;

    public LicensesController(LicensesService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<GetLicensesResponse>>> GetLicenses(
        [FromQuery] PagedRequest pagination,
        [FromQuery] long? softwareId,
        [FromQuery] int? expiringInDays,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        var query = new GetLicensesQuery(
            pagination.PageNumber, pagination.PageSize, softwareId, expiringInDays, search);
        return Ok(await _service.GetLicensesAsync(query, cancellationToken));
    }

    [HttpGet("{licenseId:long}")]
    public async Task<ActionResult<GetLicenseByIdResponse>> GetLicenseById(
        long licenseId, CancellationToken cancellationToken)
        => Ok(await _service.GetLicenseByIdAsync(new GetLicenseByIdQuery(licenseId), cancellationToken));

    [HttpPost]
    public async Task<ActionResult<CreateLicenseResponse>> CreateLicense(
        CreateLicenseCommand command, CancellationToken cancellationToken)
    {
        var result = await _service.CreateLicenseAsync(command, cancellationToken);
        return CreatedAtAction(nameof(GetLicenseById), new { licenseId = result.LicenseId }, result);
    }

    public sealed record UpdateLicenseBody(
        long LicenseTypeId,
        string? LicenseKey,
        int? QuantityPurchased,
        DateOnly? ValidFrom,
        DateOnly? ValidUntil,
        long? SupplierId,
        string? Notes);

    [HttpPut("{licenseId:long}")]
    public async Task<ActionResult<UpdateLicenseResponse>> UpdateLicense(
        long licenseId,
        [FromQuery] int expectedVersion,
        UpdateLicenseBody body,
        CancellationToken cancellationToken)
    {
        var command = new UpdateLicenseCommand(
            licenseId, expectedVersion, body.LicenseTypeId, body.LicenseKey, body.QuantityPurchased,
            body.ValidFrom, body.ValidUntil, body.SupplierId, body.Notes);
        return Ok(await _service.UpdateLicenseAsync(command, cancellationToken));
    }

    [HttpDelete("{licenseId:long}")]
    public async Task<ActionResult<DeleteLicenseResponse>> DeleteLicense(
        long licenseId,
        [FromQuery] int expectedVersion,
        CancellationToken cancellationToken)
        => Ok(await _service.DeleteLicenseAsync(new DeleteLicenseCommand(licenseId, expectedVersion), cancellationToken));

    [HttpGet("{licenseId:long}/assignments")]
    public async Task<ActionResult<PagedResult<GetLicenseAssignmentsResponse>>> GetAssignments(
        long licenseId,
        [FromQuery] PagedRequest pagination,
        [FromQuery] bool onlyActive,
        CancellationToken cancellationToken)
    {
        var query = new GetLicenseAssignmentsQuery(licenseId, pagination.PageNumber, pagination.PageSize, onlyActive);
        return Ok(await _service.GetLicenseAssignmentsAsync(query, cancellationToken));
    }

    // Equipo O persona (licencias por cuenta, p. ej. Office 365).
    public sealed record AssignLicenseBody(long? AssetId, long? UserId);

    [HttpPost("{licenseId:long}/assignments")]
    public async Task<ActionResult<AssignLicenseResponse>> Assign(
        long licenseId, AssignLicenseBody body, CancellationToken cancellationToken)
    {
        var result = await _service.AssignLicenseAsync(new AssignLicenseCommand(licenseId, body.AssetId, body.UserId), cancellationToken);
        return CreatedAtAction(nameof(GetAssignments), new { licenseId }, result);
    }

    [HttpPost("assignments/{licenseAssignmentId:long}/end")]
    public async Task<ActionResult<EndLicenseAssignmentResponse>> EndAssignment(
        long licenseAssignmentId,
        [FromQuery] int expectedVersion,
        CancellationToken cancellationToken)
        => Ok(await _service.EndLicenseAssignmentAsync(new EndLicenseAssignmentCommand(licenseAssignmentId, expectedVersion), cancellationToken));
}
