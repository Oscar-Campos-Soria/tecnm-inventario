using Mediator;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Authorization;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Features.Users.GetUsers;

public sealed class GetUsersHandler : IQueryHandler<GetUsersQuery, IReadOnlyList<GetUsersResponse>>
{
    private readonly TecnmInventarioDbContext _context;
    private readonly IRolePermissionService _rolePermissions;

    public GetUsersHandler(TecnmInventarioDbContext context, IRolePermissionService rolePermissions)
    {
        _context = context;
        _rolePermissions = rolePermissions;
    }

    public async ValueTask<IReadOnlyList<GetUsersResponse>> Handle(
        GetUsersQuery query, CancellationToken cancellationToken)
    {
        var search = (query.Search ?? "").Trim();
        var roles = query.RoleCodes?.Select(r => r.Trim().ToUpperInvariant()).Where(r => r != "").ToArray() ?? [];

        var users = _context.AppUsers.Where(u => !u.IsDeleted && u.Status == "activo");
        if (roles.Length > 0)
        {
            users = users.Where(u => roles.Contains(u.Role.Code));
        }

        var permission = query.Permission?.Trim();
        if (!string.IsNullOrEmpty(permission))
        {
            // Roles con el permiso (misma caché que la autorización) o delegación vigente de esa persona,
            // igual que IRolePermissionService.UserHasPermissionAsync, que es lo que validan los handlers.
            var permittedRoles = new List<string>();
            var roleCodes = await _context.Roles.Where(r => !r.IsDeleted).Select(r => r.Code).ToListAsync(cancellationToken);
            foreach (var code in roleCodes)
            {
                if (await _rolePermissions.HasPermissionAsync(code, permission, cancellationToken)) permittedRoles.Add(code);
            }

            var now = DateTime.UtcNow;
            var delegable = DelegablePermissions.IsDelegable(permission);
            var delegated = _context.UserPermissionGrants
                .Where(g => delegable && !g.IsDeleted && g.Permission.Code == permission && !g.Permission.IsDeleted
                            && (g.ExpiresAt == null || g.ExpiresAt > now))
                .Select(g => g.UserId);

            users = users.Where(u => !u.Role.IsDeleted
                && (permittedRoles.Contains(u.Role.Code) || delegated.Contains(u.UserId)));
        }

        // Selector para asignaciones: solo usuarios activos, top 50.
        // ILike para búsqueda insensible a mayúsculas en PostgreSQL.
        return await users
            .Where(u => search == "" ||
                EF.Functions.ILike(u.Username, $"%{search}%") ||
                EF.Functions.ILike(u.FirstName, $"%{search}%") ||
                EF.Functions.ILike(u.LastName, $"%{search}%"))
            .OrderBy(u => u.Username)
            .Take(50)
            .Select(u => new GetUsersResponse(
                u.UserId,
                u.Username,
                u.FirstName,
                u.LastName,
                u.Role.Code,
                u.Status))
            .ToListAsync(cancellationToken);
    }
}
