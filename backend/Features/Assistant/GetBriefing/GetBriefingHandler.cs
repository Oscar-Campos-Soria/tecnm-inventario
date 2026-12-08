using Mediator;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Authorization;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Features.Tickets.Shared;

namespace TecnmInventario.Api.Features.Assistant.GetBriefing;

public sealed class GetBriefingHandler : IQueryHandler<GetBriefingQuery, GetBriefingResponse>
{
    /// <summary>
    /// Marca que la tarjeta de Tecsito agrega al final de la descripción al crear el ticket.
    /// shortcut: marca en el texto porque tickets no tiene columna de origen; si se agrega (scripts/_pendiente-tecsito.sql), filtrar por ella.
    /// </summary>
    public const string TicketTag = "[Creado con Tecsito]";
    public const int LatestCount = 5;

    private readonly TecnmInventarioDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IRolePermissionService _permissions;

    public GetBriefingHandler(TecnmInventarioDbContext context, ICurrentUserService currentUser, IRolePermissionService permissions)
    {
        _context = context;
        _currentUser = currentUser;
        _permissions = permissions;
    }

    public async ValueTask<GetBriefingResponse> Handle(GetBriefingQuery query, CancellationToken cancellationToken)
    {
        if (!await TicketAccess.IsManagerAsync(_permissions, _currentUser, cancellationToken))
            throw new ForbiddenAccessException("Solo quien atiende tickets puede ver este resumen.");

        var open = TicketStatusCodes.Open.ToArray();
        var unassigned = _context.Tickets.AsNoTracking().Where(t => t.AssignedTo == null && open.Contains(t.Status));
        var total = await unassigned.CountAsync(cancellationToken);
        var fromTecsito = await unassigned.CountAsync(t => t.Description != null && t.Description.Contains(TicketTag), cancellationToken);
        var latest = await unassigned.OrderByDescending(t => t.CreatedAt).Take(LatestCount)
            .Select(t => new
            {
                t.TicketId, t.Title, t.CreatedAt, t.Version,
                Requester = t.Requester.FirstName + " " + t.Requester.LastName,
                Mine = t.Description != null && t.Description.Contains(TicketTag),
            }).ToListAsync(cancellationToken);
        return new GetBriefingResponse(total, fromTecsito,
            latest.Select(t => new BriefingTicket(t.TicketId, t.Title, t.Requester.Trim(), t.CreatedAt, t.Version, t.Mine)).ToList());
    }
}
