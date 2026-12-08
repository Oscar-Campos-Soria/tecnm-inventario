using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Features.Cli.CreateCliCode;

namespace TecnmInventario.Api.Features.Cli;

[ApiController]
[Route("api/cli")]
public class CliController : ControllerBase
{
    private readonly IMediator _mediator;

    public CliController(IMediator mediator)
    {
        _mediator = mediator;
    }

    // users.view solo lo tiene ADMIN: es el permiso que marca a un administrador; no se crea uno nuevo para 28 permisos.
    [HttpPost("codes")]
    [Authorize(Policy = "users.view")]
    public async Task<ActionResult<CreateCliCodeResponse>> CreateCode(CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new CreateCliCodeCommand(), cancellationToken));
}
