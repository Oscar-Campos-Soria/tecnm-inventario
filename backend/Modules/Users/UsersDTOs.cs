
namespace TecnmInventario.Api.Modules.Users;

/// <param name="RoleCodes">Filtro opcional por rol, p. ej. ["ADMIN","USUARIO_GENERAL"].</param>
/// <param name="Permission">
/// Filtro opcional por permiso efectivo del rol (selector de técnicos: tickets.manage, incidents.resolve).
/// </param>
public sealed record GetUsersQuery(string? Search, IReadOnlyList<string>? RoleCodes = null, string? Permission = null);

public sealed record GetUsersResponse(
    long UserId,
    string Username,
    string FirstName,
    string LastName,
    string RoleCode,
    string Status);
