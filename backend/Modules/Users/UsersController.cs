using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Common.Pagination;
using TecnmInventario.Api.Modules.Users;

namespace TecnmInventario.Api.Modules.Users;

/// <summary>
/// Selectores (asignación de técnicos), alta previa desde LoginControl (users.import) y asignación del rol
/// TECNICO o USUARIO_GENERAL (users.roles.assign). Los usuarios nacen en LoginControl; ADMIN sale de ADMIN_EMAILS.
/// </summary>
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
    [Authorize(Policy = "users.import")]
    public async Task<ActionResult<IReadOnlyList<DirectoryUserResponse>>> SearchDirectory(
        [FromQuery] string? q, CancellationToken cancellationToken)
        => Ok(await _service.SearchDirectoryAsync(new SearchDirectoryQuery(q), cancellationToken));

    /// <summary>Da de alta (o liga) a la persona; idempotente.</summary>
    [HttpPost("directory/{centralUserId:guid}/import")]
    [Authorize(Policy = "users.import")]
    public async Task<ActionResult<ImportDirectoryUserResponse>> ImportDirectoryUser(
        Guid centralUserId, CancellationToken cancellationToken)
        => Ok(await _service.ImportDirectoryUserAsync(new ImportDirectoryUserCommand(centralUserId), cancellationToken));

    /// <summary>Cuentas del inventario con su rol (pantalla Usuarios).</summary>
    [HttpGet("accounts")]
    [Authorize(Policy = "users.roles.assign")]
    public async Task<ActionResult<PagedResult<UserAccountResponse>>> GetAccounts(
        [FromQuery] string? search, [FromQuery] PagedRequest pagination, CancellationToken cancellationToken)
        => Ok(await _service.GetUserAccountsAsync(
            new GetUserAccountsQuery(search, pagination.PageNumber, pagination.PageSize), cancellationToken));

    public sealed record AssignRoleBody(string Role, int ExpectedVersion);

    /// <summary>Asigna TECNICO o USUARIO_GENERAL (nunca ADMIN, ni a un ADMIN, ni a uno mismo).</summary>
    [HttpPut("{userId:long}/role")]
    [Authorize(Policy = "users.roles.assign")]
    public async Task<ActionResult<AssignUserRoleResponse>> AssignRole(
        long userId, [FromBody] AssignRoleBody body, CancellationToken cancellationToken)
        => Ok(await _service.AssignUserRoleAsync(
            new AssignUserRoleCommand(userId, body.Role, body.ExpectedVersion), cancellationToken));
}
