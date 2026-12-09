using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Modules.Users;

namespace TecnmInventario.Api.Modules.Users;

/// <summary>Solo el listado para selectores (asignación de técnicos); los usuarios nacen en LoginControl.</summary>
[ApiController]
[Route("api/[controller]")]
public class UsersController : ControllerBase
{
    private readonly UsersService _service;

    public UsersController(UsersService service)
    {
        _service = service;
    }

    [HttpGet]
    [Authorize(Policy = "users.view")]
    public async Task<ActionResult<IReadOnlyList<GetUsersResponse>>> GetUsers(
        [FromQuery] string? search,
        [FromQuery] string? roles,
        [FromQuery] string? permission,
        CancellationToken cancellationToken)
    {
        // permission=tickets.manage: selector de técnicos (rol con el permiso). roles=ADMIN,... sigue disponible.
        var roleCodes = roles?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var result = await _service.GetUsersAsync(new GetUsersQuery(search, roleCodes, permission), cancellationToken);
        return Ok(result);
    }
}
