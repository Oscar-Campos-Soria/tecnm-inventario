using Mediator;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Authorization;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Deletion;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Features.Users.RevokePermission;

public sealed class RevokePermissionHandler : ICommandHandler<RevokePermissionCommand, RevokePermissionResponse>
{
    private readonly TecnmInventarioDbContext _context;
    private readonly ISoftDeleteAuditor _softDeleteAuditor;
    private readonly IRolePermissionService _rolePermissions;
    private readonly ITransactionHooks _hooks;

    public RevokePermissionHandler(
        TecnmInventarioDbContext context,
        ISoftDeleteAuditor softDeleteAuditor,
        IRolePermissionService rolePermissions,
        ITransactionHooks hooks)
    {
        _context = context;
        _softDeleteAuditor = softDeleteAuditor;
        _rolePermissions = rolePermissions;
        _hooks = hooks;
    }

    public async ValueTask<RevokePermissionResponse> Handle(RevokePermissionCommand command, CancellationToken cancellationToken)
    {
        var grant = await _context.UserPermissionGrants
            .Include(g => g.Permission)
            .FirstOrDefaultAsync(
                g => g.UserPermissionGrantId == command.GrantId && g.UserId == command.UserId, cancellationToken)
            ?? throw new KeyNotFoundException("La delegación indicada no existe.");

        _hooks.OnCommit(() =>
        {
            _rolePermissions.InvalidateUserCache(grant.UserId);
            return Task.CompletedTask;
        });

        await _softDeleteAuditor.DeleteAsync(
            grant,
            recordId: grant.UserPermissionGrantId,
            expectedVersion: command.ExpectedVersion,
            tableName: "user_permission_grants",
            snapshotBeforeDelete: new { grant.UserId, PermissionCode = grant.Permission.Code, grant.ExpiresAt, grant.Notes },
            cancellationToken);

        return new RevokePermissionResponse(grant.UserPermissionGrantId, grant.UserId);
    }
}
