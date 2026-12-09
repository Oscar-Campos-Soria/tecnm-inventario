using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Modules.Profile;

namespace TecnmInventario.Api.Modules.Profile;

// Cuenta propia (solo lectura): basta con haber iniciado sesión (política por defecto).
[ApiController]
[Route("api/auth/profile")]
public class ProfileController : ControllerBase
{
    private readonly ProfileService _service;

    public ProfileController(ProfileService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<GetProfileResponse>> Get(CancellationToken cancellationToken)
        => Ok(await _service.GetProfileAsync(new GetProfileQuery(), cancellationToken));
}
