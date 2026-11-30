using Mediator;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Authorization;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Features.Users.GetPermissionGrants;

public sealed class GetPermissionGrantsHandler : IQueryHandler<GetPermissionGrantsQuery, GetPermissionGrantsResponse>
{
    private readonly TecnmInventarioDbContext _context;

    public GetPermissionGrantsHandler(TecnmInventarioDbContext context)
    {
        _context = context;
    }

    public async ValueTask<GetPermissionGrantsResponse> Handle(GetPermissionGrantsQuery query, CancellationToken cancellationToken)
    {
        var user = await _context.AppUsers.AsNoTracking()
            .Where(u => u.UserId == query.UserId && !u.IsDeleted)
            .Select(u => new
            {
                u.UserId,
                RoleCode = u.Role.Code,
                RoleName = u.Role.Name,
                RolePermissions = u.Role.Permissions.Select(p => p.Code).ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("El usuario solicitado no existe.");

        var now = DateTime.UtcNow;
        var grants = await _context.UserPermissionGrants.AsNoTracking()
            .Where(g => g.UserId == query.UserId)
            .OrderBy(g => g.Permission.Code)
            .Select(g => new PermissionGrantItem(
                g.UserPermissionGrantId, g.Permission.Code, g.Permission.Name, g.ExpiresAt,
                g.ExpiresAt != null && g.ExpiresAt <= now, g.Notes, g.CreatedAt,
                g.CreatedByNavigation != null ? g.CreatedByNavigation.FirstName + " " + g.CreatedByNavigation.LastName : null,
                g.Version))
            .ToListAsync(cancellationToken);

        var taken = user.RolePermissions.Concat(grants.Select(g => g.PermissionCode)).ToHashSet();
        var delegable = (await _context.Permissions.AsNoTracking()
                .Where(p => !p.IsDeleted)
                .OrderBy(p => p.Code)
                .Select(p => new PermissionOption(p.Code, p.Name))
                .ToListAsync(cancellationToken))
            .Where(p => !taken.Contains(p.Code) && DelegablePermissions.IsDelegable(p.Code))
            .ToList();

        return new GetPermissionGrantsResponse(
            user.UserId, user.RoleCode, user.RoleName, user.RolePermissions.Order().ToList(), grants, delegable);
    }
}
