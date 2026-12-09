using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Authorization;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Modules.Users;

public sealed class UsersService
{
    private readonly TecnmInventarioDbContext _context;
    private readonly IRolePermissionService _rolePermissions;
    private readonly IValidationRunner _validation;
    private readonly ITransactionRunner _transactions;

    public UsersService(
        TecnmInventarioDbContext context,
        IRolePermissionService rolePermissions,
        IValidationRunner validation,
        ITransactionRunner transactions)
    {
        _context = context;
        _rolePermissions = rolePermissions;
        _validation = validation;
        _transactions = transactions;
    }

    
    public async Task<IReadOnlyList<GetUsersResponse>> GetUsersAsync(
        GetUsersQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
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
            // Roles con el permiso (misma caché que la autorización).
            var permittedRoles = new List<string>();
            var roleCodes = await _context.Roles.Where(r => !r.IsDeleted).Select(r => r.Code).ToListAsync(cancellationToken);
            foreach (var code in roleCodes)
            {
                if (await _rolePermissions.HasPermissionAsync(code, permission, cancellationToken)) permittedRoles.Add(code);
            }

            users = users.Where(u => !u.Role.IsDeleted && permittedRoles.Contains(u.Role.Code));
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
