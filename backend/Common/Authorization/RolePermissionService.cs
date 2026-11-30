using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Common.Authorization;

public sealed class RolePermissionService : IRolePermissionService
{
    private readonly TecnmInventarioDbContext _dbContext;
    private readonly IMemoryCache _cache;

    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    public RolePermissionService(TecnmInventarioDbContext dbContext, IMemoryCache cache)
    {
        _dbContext = dbContext;
        _cache = cache;
    }

    public async Task<bool> HasPermissionAsync(string roleCode, string permissionCode, CancellationToken cancellationToken)
    {
        var permissions = await _cache.GetOrCreateAsync(
            CacheKeyForRole(roleCode),
            async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = CacheDuration;
                return await _dbContext.Roles
                    .Where(r => r.Code == roleCode && !r.IsDeleted)
                    .SelectMany(r => r.Permissions.Select(p => p.Code))
                    .ToListAsync(cancellationToken);
            });

        return permissions is not null && permissions.Contains(permissionCode);
    }

    public void InvalidateCache(string roleCode)
    {
        _cache.Remove(CacheKeyForRole(roleCode));
    }

    public async Task<bool> UserHasPermissionAsync(
        long? userId, string roleCode, string permissionCode, CancellationToken cancellationToken)
    {
        if (await HasPermissionAsync(roleCode, permissionCode, cancellationToken)) return true;
        return userId is { } id && (await GetDelegatedPermissionsAsync(id, cancellationToken)).Contains(permissionCode);
    }

    public async Task<IReadOnlyList<string>> GetDelegatedPermissionsAsync(long userId, CancellationToken cancellationToken)
    {
        var grants = await _cache.GetOrCreateAsync(
            CacheKeyForUser(userId),
            async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = CacheDuration;
                return await _dbContext.UserPermissionGrants
                    .Where(g => g.UserId == userId && !g.Permission.IsDeleted)
                    .Select(g => new { g.Permission.Code, g.ExpiresAt })
                    .ToListAsync(cancellationToken);
            });

        // El vencimiento se evalúa en cada consulta (la caché puede ser más vieja que la fecha de fin).
        // Aunque alguien inserte a mano un permiso de administración, aquí no cuenta.
        var now = DateTime.UtcNow;
        return grants is null
            ? []
            : grants.Where(g => (g.ExpiresAt is null || g.ExpiresAt > now) && DelegablePermissions.IsDelegable(g.Code))
                .Select(g => g.Code).Distinct().ToList();
    }

    public void InvalidateUserCache(long userId)
    {
        _cache.Remove(CacheKeyForUser(userId));
    }

    private static string CacheKeyForRole(string roleCode) => $"role-permissions:{roleCode}";

    private static string CacheKeyForUser(long userId) => $"user-grants:{userId}";
}
