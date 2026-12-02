using Mediator;

namespace TecnmInventario.Api.Features.Users.GetUsers;

/// <param name="RoleCodes">Filtro opcional por rol, p. ej. ["ADMIN","TECNICO"].</param>
/// <param name="Permission">
/// Filtro opcional por permiso efectivo: rol que lo tiene o delegación vigente de la persona
/// (selector de técnicos: tickets.manage, incidents.resolve). Mismo criterio que validan los handlers.
/// </param>
public sealed record GetUsersQuery(string? Search, IReadOnlyList<string>? RoleCodes = null, string? Permission = null)
    : IQuery<IReadOnlyList<GetUsersResponse>>;
