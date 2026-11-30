using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Common.Middleware;
using TecnmInventario.Api.Common.Security;

namespace TecnmInventario.Api.Common.Authorization;

/// <summary>
/// Un [Authorize(Policy = ...)] que falla con usuario autenticado responde 403
/// application/problem+json con el texto fijo de la regla 21 (el mismo que
/// ForbiddenAccessException en ExceptionHandlingMiddleware), en vez de un 403
/// vacío. El cuerpo no revela el permiso, el rol ni la política: ese detalle va
/// solo al log. Sin usuario autenticado (y en cualquier otro caso) se delega en
/// el manejador por defecto: el 401 del challenge no cambia.
/// </summary>
public sealed class ProblemDetailsAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();
    private readonly ILogger<ProblemDetailsAuthorizationResultHandler> _logger;

    public ProblemDetailsAuthorizationResultHandler(ILogger<ProblemDetailsAuthorizationResultHandler> logger)
    {
        _logger = logger;
    }

    public async Task HandleAsync(
        RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (!authorizeResult.Forbidden || context.User.Identity?.IsAuthenticated != true)
        {
            await _default.HandleAsync(next, context, policy, authorizeResult);
            return;
        }

        var permissions = policy.Requirements.OfType<PermissionRequirement>().Select(r => r.PermissionCode).ToArray();
        var role = context.RequestServices.GetService<ICurrentUserService>()?.RoleCode;
        _logger.LogWarning(
            "Acceso prohibido por política en {Method} {Path}: rol={Role} permisos requeridos={Permissions}",
            context.Request.Method, context.Request.Path, role ?? "(sin rol)",
            permissions.Length > 0 ? string.Join(",", permissions) : "(otros requisitos)");

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsJsonAsync(
            new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Acceso prohibido",
                Detail = ExceptionHandlingMiddleware.ForbiddenMessage,
                Instance = context.Request.Path
            },
            options: null,
            contentType: "application/problem+json");
    }
}
