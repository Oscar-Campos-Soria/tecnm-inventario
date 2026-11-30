namespace TecnmInventario.Api.Features.Users.GetPermissionGrants;

public sealed record PermissionOption(string Code, string Name);

public sealed record PermissionGrantItem(
    long GrantId,
    string PermissionCode,
    string PermissionName,
    DateTime? ExpiresAt,
    bool IsExpired,
    string? Notes,
    DateTime CreatedAt,
    string? CreatedByName,
    int Version);

/// <summary>
/// Lo que el rol ya da, las delegaciones (vigentes y vencidas, sin las retiradas) y lo que todavía se puede delegar
/// (ni del rol, ni ya delegado, ni de administración).
/// </summary>
public sealed record GetPermissionGrantsResponse(
    long UserId,
    string RoleCode,
    string RoleName,
    IReadOnlyList<string> RolePermissions,
    IReadOnlyList<PermissionGrantItem> Grants,
    IReadOnlyList<PermissionOption> Delegable);
