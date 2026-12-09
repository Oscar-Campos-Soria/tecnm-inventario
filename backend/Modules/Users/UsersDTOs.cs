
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
