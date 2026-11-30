using Mediator;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Authorization;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Features.Users.GrantPermission;

public sealed class GrantPermissionHandler : ICommandHandler<GrantPermissionCommand, GrantPermissionResponse>
{
    private readonly TecnmInventarioDbContext _context;
    private readonly IAuditLogService _auditLog;
    private readonly IRolePermissionService _rolePermissions;
    private readonly ITransactionHooks _hooks;
    private readonly ICurrentUserService _currentUser;

    public GrantPermissionHandler(
        TecnmInventarioDbContext context,
        IAuditLogService auditLog,
        IRolePermissionService rolePermissions,
        ITransactionHooks hooks,
        ICurrentUserService currentUser)
    {
        _context = context;
        _auditLog = auditLog;
        _rolePermissions = rolePermissions;
        _hooks = hooks;
        _currentUser = currentUser;
    }

    public async ValueTask<GrantPermissionResponse> Handle(GrantPermissionCommand command, CancellationToken cancellationToken)
    {
        var code = command.PermissionCode.Trim();
        if (!DelegablePermissions.IsDelegable(code))
            throw new BusinessRuleViolationException("Ese permiso es de administración y no se puede delegar.");

        var user = await _context.AppUsers
            .Where(u => u.UserId == command.UserId && !u.IsDeleted)
            .Select(u => new
            {
                u.UserId,
                u.Username,
                RoleCode = u.Role.Code,
                RolePermissions = u.Role.Permissions.Select(p => p.Code).ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("El usuario solicitado no existe.");

        var permission = await _context.Permissions
            .FirstOrDefaultAsync(p => p.Code == code && !p.IsDeleted, cancellationToken)
            ?? throw new BusinessRuleViolationException("El permiso indicado no existe.");

        if (user.RolePermissions.Contains(code))
            throw new BusinessRuleViolationException(
                $"El rol {user.RoleCode} ya incluye ese permiso; no hace falta delegarlo.");

        // Una delegación por usuario y permiso, también si venció: se retira y se vuelve a dar.
        if (await _context.UserPermissionGrants.AnyAsync(
                g => g.UserId == user.UserId && g.PermissionId == permission.PermissionId, cancellationToken))
            throw new BusinessRuleViolationException(
                "El usuario ya tiene ese permiso delegado. Retíralo primero si quieres cambiar su vencimiento.");

        var grant = new UserPermissionGrant
        {
            UserId = user.UserId,
            PermissionId = permission.PermissionId,
            ExpiresAt = command.ExpiresAt?.ToUniversalTime(),
            Notes = string.IsNullOrWhiteSpace(command.Notes) ? null : command.Notes.Trim(),
            CreatedBy = _currentUser.UserId,
        };
        _context.UserPermissionGrants.Add(grant);

        // La caché de delegaciones se limpia solo si la transacción se confirma.
        _hooks.OnCommit(() =>
        {
            _rolePermissions.InvalidateUserCache(user.UserId);
            return Task.CompletedTask;
        });

        await _context.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            tableName: "user_permission_grants",
            recordId: grant.UserPermissionGrantId,
            action: "INSERT",
            oldData: null,
            newData: new { grant.UserId, user.Username, PermissionCode = code, grant.ExpiresAt, grant.Notes },
            cancellationToken);

        return new GrantPermissionResponse(grant.UserPermissionGrantId, user.UserId, code, grant.ExpiresAt, grant.Version);
    }
}
