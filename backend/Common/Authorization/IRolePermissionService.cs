namespace TecnmInventario.Api.Common.Authorization;

/// <summary>
/// Fuente única de verdad para "¿este rol tiene este permiso?", cacheada.
/// Consumida tanto por PermissionAuthorizationHandler (policies de ASP.NET Core)
/// como por Handlers que necesitan resolver permisos dinámicamente en tiempo
/// de ejecución (ej. Documents, según el OwnerType).
/// </summary>
public interface IRolePermissionService
{
    Task<bool> HasPermissionAsync(string roleCode, string permissionCode, CancellationToken cancellationToken);

    /// <summary>
    /// Invalida la entrada de caché de un rol. Debe llamarse siempre que
    /// role_permissions cambie para ese rol (ej. desde AssignPermissions),
    /// para que el cambio surta efecto sin esperar el TTL.
    /// </summary>
    void InvalidateCache(string roleCode);

    /// <summary>
    /// Permiso efectivo de un usuario: el de su rol o una delegación vigente (user_permission_grants).
    /// Por omisión solo mira el rol (implementaciones de prueba sin delegaciones).
    /// </summary>
    Task<bool> UserHasPermissionAsync(long? userId, string roleCode, string permissionCode, CancellationToken cancellationToken)
        => HasPermissionAsync(roleCode, permissionCode, cancellationToken);

    /// <summary>Códigos delegados y vigentes del usuario (para armar la sesión y el menú).</summary>
    Task<IReadOnlyList<string>> GetDelegatedPermissionsAsync(long userId, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<string>>([]);

    /// <summary>Invalida las delegaciones cacheadas de un usuario (al otorgar o retirar).</summary>
    void InvalidateUserCache(long userId) { }
}
