using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace TecnmInventario.Api.Common.Authorization;

public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    private readonly IRolePermissionService _rolePermissionService;

    public PermissionAuthorizationHandler(IRolePermissionService rolePermissionService)
    {
        _rolePermissionService = rolePermissionService;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        var roleCode = context.User.FindFirst(ClaimTypes.Role)?.Value;
        if (string.IsNullOrEmpty(roleCode))
        {
            return;
        }

        // Rol + delegaciones vigentes del usuario (sub del JWT).
        long? userId = long.TryParse(
            context.User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value
                ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null;
        var hasPermission = await _rolePermissionService.UserHasPermissionAsync(
            userId,
            roleCode, requirement.PermissionCode, CancellationToken.None);

        if (hasPermission)
        {
            context.Succeed(requirement);
        }
    }
}
