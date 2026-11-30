namespace TecnmInventario.Api.Common.Authorization;

/// <summary>Qué permisos se pueden delegar a un usuario: todos menos los que administran usuarios y roles.</summary>
public static class DelegablePermissions
{
    public static readonly IReadOnlySet<string> NonDelegable =
        new HashSet<string>(StringComparer.Ordinal) { "users.manage", "users.register", "roles.manage" };

    public static bool IsDelegable(string permissionCode) => !NonDelegable.Contains(permissionCode);
}
