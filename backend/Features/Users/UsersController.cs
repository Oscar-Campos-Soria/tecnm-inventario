using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Features.Users.GetUsers;

namespace TecnmInventario.Api.Features.Users;

/// <summary>Solo el listado para selectores (asignación de técnicos); los usuarios nacen en LoginControl.</summary>
[ApiController]
[Route("api/[controller]")]
public class UsersController : ControllerBase
{
    private readonly IMediator _mediator;

    public UsersController(IMediator mediator)
    {
        _mediator = mediator;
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
        var result = await _mediator.Send(new GetUsersQuery(search, roleCodes, permission), cancellationToken);
        return Ok(result);
    }
}
