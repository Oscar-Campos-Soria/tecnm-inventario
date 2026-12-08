using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Features.Auth.CentralLogin;
using TecnmInventario.Api.Features.Auth.GetMe;
using TecnmInventario.Api.Features.Auth.GetProviders;
using TecnmInventario.Api.Features.Auth.Logout;
using TecnmInventario.Api.Features.Auth.Refresh;
using TecnmInventario.Api.Features.Auth.Shared;

namespace TecnmInventario.Api.Features.Auth;

/// <summary>
/// La sesión viaja en cookies HttpOnly (tecnm_at / tecnm_rt) que escriben los
/// Handlers vía IAuthCookieWriter; ningún endpoint devuelve tokens en el cuerpo.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IMediator _mediator;

    public AuthController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Refresh)]
    public async Task<ActionResult<AuthUserResponse>> Refresh(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new RefreshSessionCommand(), cancellationToken);
        return Ok(result);
    }

    // Anónimo: el JWT de acceso puede haber expirado y aun así hay que
    // revocar el refresh y borrar las cookies.
    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await _mediator.Send(new LogoutCommand(), cancellationToken);
        return NoContent();
    }

    [HttpGet("me")]
    public async Task<ActionResult<AuthUserResponse>> Me(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetMeQuery(), cancellationToken);
        return Ok(result);
    }

    [HttpGet("providers")]
    [AllowAnonymous]
    public async Task<ActionResult<GetProvidersResponse>> Providers(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetProvidersQuery(), cancellationToken);
        return Ok(result);
    }

    // Ruta fija que LoginControl resuelve sobre la URL del sitio: ?ticket= (paso 1) o ?code=&state= (paso 2).
    // El "/" inicial la saca del prefijo api/auth: nginx y el proxy de Vite la mandan a la API en el origen de la SPA.
    [HttpGet("/auth/remote-login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Login)]
    public async Task<IActionResult> CentralLogin(
        [FromQuery] string? ticket,
        [FromQuery] string? code,
        [FromQuery] string? state,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new CentralLoginCommand(ticket, code, state), cancellationToken);
        return Redirect(result.RedirectUrl);
    }
}
