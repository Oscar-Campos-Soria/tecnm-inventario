using Mediator;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Features.Profile.GetProfile;

namespace TecnmInventario.Api.Features.Profile;

// Cuenta propia (solo lectura): basta con haber iniciado sesión (política por defecto).
[ApiController]
[Route("api/auth/profile")]
public class ProfileController : ControllerBase
{
    private readonly IMediator _mediator;

    public ProfileController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<GetProfileResponse>> Get(CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new GetProfileQuery(), cancellationToken));
}
