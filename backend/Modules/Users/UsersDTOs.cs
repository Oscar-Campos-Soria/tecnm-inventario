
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

/// <param name="Q">Texto a buscar en LoginControl: correo (con @), matrícula (sin espacios y con dígito) o nombre completo.</param>
public sealed record SearchDirectoryQuery(string? Q);

public sealed record DirectoryUserResponse(
    Guid CentralUserId,
    string FullName,
    string Email,
    string? EnrollmentNumber,
    string? Career,
    int? Semester,
    long? LocalUserId);

public sealed record ImportDirectoryUserCommand(Guid CentralUserId);

public sealed record ImportDirectoryUserResponse(long UserId, string FullName, string Email, bool Created);

/// <summary>Cuentas del inventario para asignar rol (pantalla Usuarios; users.roles.assign).</summary>
public sealed record GetUserAccountsQuery(string? Search, int PageNumber = 1, int PageSize = 20);

/// <param name="CanAssignRole">
/// false para las cuentas ADMIN (las gobierna Auth:AdminEmails) y para la propia cuenta.
/// </param>
public sealed record UserAccountResponse(
    long UserId,
    string Username,
    string FullName,
    string Email,
    string RoleCode,
    string Status,
    int Version,
    bool CanAssignRole);

/// <param name="Role">Solo TECNICO o USUARIO_GENERAL: ADMIN sale de Auth:AdminEmails en cada login.</param>
public sealed record AssignUserRoleCommand(long UserId, string Role, int ExpectedVersion);

public sealed record AssignUserRoleResponse(long UserId, string RoleCode, int Version);
