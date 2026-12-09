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

    /// <summary>Busca personas en LoginControl (alta previa al primer login).</summary>
    [HttpGet("directory")]
    [Authorize(Policy = "assets.update")]
    public async Task<ActionResult<IReadOnlyList<DirectoryUserResponse>>> SearchDirectory(
        [FromQuery] string? q, CancellationToken cancellationToken)
        => Ok(await _service.SearchDirectoryAsync(new SearchDirectoryQuery(q), cancellationToken));

    /// <summary>Da de alta (o liga) a la persona; idempotente.</summary>
    [HttpPost("directory/{centralUserId:guid}/import")]
    [Authorize(Policy = "assets.update")]
    public async Task<ActionResult<ImportDirectoryUserResponse>> ImportDirectoryUser(
        Guid centralUserId, CancellationToken cancellationToken)
        => Ok(await _service.ImportDirectoryUserAsync(new ImportDirectoryUserCommand(centralUserId), cancellationToken));
}
