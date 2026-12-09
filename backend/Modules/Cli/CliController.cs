using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Modules.Cli;

namespace TecnmInventario.Api.Modules.Cli;

[ApiController]
[Route("api/cli")]
public class CliController : ControllerBase
{
    private readonly CliService _service;

    public CliController(CliService service)
    {
        _service = service;
    }

    // users.view solo lo tiene ADMIN: es el permiso que marca a un administrador; no se crea uno nuevo para 28 permisos.
    [HttpPost("codes")]
    [Authorize(Policy = "users.view")]
    public async Task<ActionResult<CreateCliCodeResponse>> CreateCode(CancellationToken cancellationToken)
        => Ok(await _service.CreateCliCodeAsync(new CreateCliCodeCommand(), cancellationToken));
}
