using Mediator;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Authorization;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Features.History.Shared;
using TecnmInventario.Api.Features.Tickets.Shared;

namespace TecnmInventario.Api.Features.Tickets.GetTicketTimeline;

/// <summary>
/// Cambios del ticket (alta, asignación, estados, resolución, cierre). Misma visibilidad que el detalle:
/// sin tickets.manage solo los propios (ajeno = 404). Los comentarios no entran: viven en la conversación,
/// donde ya se filtran las notas internas.
/// </summary>
public sealed class GetTicketTimelineHandler : IQueryHandler<GetTicketTimelineQuery, IReadOnlyList<ActivityEvent>>
{
    private const int MaxEvents = 100;
    private readonly TecnmInventarioDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IRolePermissionService _rolePermissions;

    public GetTicketTimelineHandler(
        TecnmInventarioDbContext context, ICurrentUserService currentUser, IRolePermissionService rolePermissions)
    {
        _context = context;
        _currentUser = currentUser;
        _rolePermissions = rolePermissions;
    }

    public async ValueTask<IReadOnlyList<ActivityEvent>> Handle(GetTicketTimelineQuery query, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var isManager = await TicketAccess.IsManagerAsync(_rolePermissions, _currentUser, cancellationToken);
        await TicketAccess.GetVisibleAsync(_context, query.TicketId, userId, isManager, cancellationToken);

        var rows = await _context.AuditLogs.AsNoTracking()
            .Where(l => l.TableName == "tickets" && l.RecordId == query.TicketId)
            .OrderByDescending(l => l.AuditLogId)
            .Take(MaxEvents)
            .Select(l => new
            {
                Row = l,
                By = l.PerformedByNavigation != null ? l.PerformedByNavigation.FirstName + " " + l.PerformedByNavigation.LastName : null,
            })
            .ToListAsync(cancellationToken);

        return rows.OrderBy(r => r.Row.AuditLogId).Select(r => ActivityEvents.From(r.Row, r.By)).ToList();
    }
}
