using Mediator;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Features.History.Shared;

namespace TecnmInventario.Api.Features.Incidents.GetIncidentTimeline;

/// <summary>
/// Cambios del incidente (alta, asignación, estados, resolución) y de lo que lo referencia por IncidentId
/// (ticket ligado, mantenimiento correctivo). Más antiguo primero; últimos 100.
/// </summary>
public sealed class GetIncidentTimelineHandler : IQueryHandler<GetIncidentTimelineQuery, IReadOnlyList<ActivityEvent>>
{
    private const int MaxEvents = 100;
    private readonly TecnmInventarioDbContext _context;

    public GetIncidentTimelineHandler(TecnmInventarioDbContext context)
    {
        _context = context;
    }

    public async ValueTask<IReadOnlyList<ActivityEvent>> Handle(GetIncidentTimelineQuery query, CancellationToken cancellationToken)
    {
        if (!await _context.Incidents.AnyAsync(i => i.IncidentId == query.IncidentId, cancellationToken))
            throw new KeyNotFoundException("El incidente solicitado no existe.");

        var id = query.IncidentId;
        var idText = id.ToString();
        // Snapshots en PascalCase (System.Text.Json): la clave es "IncidentId". Parámetros interpolados: sin inyección.
        var rows = await _context.AuditLogs
            .FromSqlInterpolated($@"SELECT * FROM inventario.audit_log
                WHERE (table_name = 'incidents' AND record_id = {id})
                   OR (table_name <> 'incidents' AND new_data ->> 'IncidentId' = {idText})")
            .AsNoTracking()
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
