using Mediator;

namespace TecnmInventario.Api.Features.Users.GetUsers;

/// <param name="RoleCodes">Filtro opcional por rol, p. ej. ["ADMIN","USUARIO_GENERAL"].</param>
/// <param name="Permission">
/// Filtro opcional por permiso efectivo del rol (selector de técnicos: tickets.manage, incidents.resolve).
/// </param>
public sealed record GetUsersQuery(string? Search, IReadOnlyList<string>? RoleCodes = null, string? Permission = null)
    : IQuery<IReadOnlyList<GetUsersResponse>>;
