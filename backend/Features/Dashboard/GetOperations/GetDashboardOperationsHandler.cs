using Mediator;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Pdf;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Features.Dashboard.GetOperations;

/// <summary>
/// Panel operativo. Las fechas se traen y se agrupan en memoria por día local (México): EF no traduce
/// AT TIME ZONE. Sin caché: el panel se refresca solo cada minuto y debe mostrar lo último.
/// </summary>
public sealed class GetDashboardOperationsHandler : IQueryHandler<GetDashboardOperationsQuery, GetDashboardOperationsResponse>
{
    public const int TrendDays = 30;
    public const int WarrantyDays = 30;
    public const int MaintenanceDays = 14;

    private readonly TecnmInventarioDbContext _context;
    private readonly TimeProvider _timeProvider;

    public GetDashboardOperationsHandler(TecnmInventarioDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async ValueTask<GetDashboardOperationsResponse> Handle(GetDashboardOperationsQuery query, CancellationToken ct)
    {
        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(PdfLayout.MexicoTime(nowUtc));
        var firstDay = today.AddDays(-(TrendDays - 1));
        // Un día de margen: el día local se decide abajo, fila por fila.
        var fromUtc = firstDay.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(-1);
        var weekStart = today.AddDays(-(((int)today.DayOfWeek + 6) % 7)); // lunes

        var tickets = _context.Tickets.AsNoTracking();
        var open = tickets.Where(t => TicketStatusCodes.Open.Contains(t.Status));

        var statusCounts = await tickets.GroupBy(t => t.Status)
            .Select(g => new { Code = g.Key, Count = g.Count() }).ToListAsync(ct);
        var byStatus = TicketStatusCodes.All
            .Select(c => new TicketCount(c, StatusName(c), statusCounts.FirstOrDefault(s => s.Code == c)?.Count ?? 0))
            .ToList();
        var openCount = byStatus.Where(s => TicketStatusCodes.Open.Contains(s.Code)).Sum(s => s.Count);
        var unassigned = await open.CountAsync(t => t.AssignedTo == null, ct);

        var byPriority = await _context.IncidentPriorities.AsNoTracking()
            .Where(p => !p.IsDeleted).OrderBy(p => p.IncidentPriorityId)
            .Select(p => new TicketCount(p.Code, p.Name,
                _context.Tickets.Count(t => t.IncidentPriorityId == p.IncidentPriorityId && TicketStatusCodes.Open.Contains(t.Status))))
            .ToListAsync(ct);

        var recent = await tickets.Where(t => t.CreatedAt >= fromUtc || t.ResolvedAt >= fromUtc || t.ClosedAt >= fromUtc)
            .Select(t => new { t.CreatedAt, t.ResolvedAt, t.ClosedAt }).ToListAsync(ct);
        static DateOnly Day(DateTime utc) => DateOnly.FromDateTime(PdfLayout.MexicoTime(utc));
        var created = recent.Where(t => t.CreatedAt >= fromUtc).GroupBy(t => Day(t.CreatedAt)).ToDictionary(g => g.Key, g => g.Count());
        // Cerrado = resuelto o, si nunca se resolvió, cerrado/cancelado.
        var closedDates = recent.Select(t => t.ResolvedAt ?? t.ClosedAt).Where(d => d is not null && d >= fromUtc).Select(d => Day(d!.Value));
        var closed = closedDates.GroupBy(d => d).ToDictionary(g => g.Key, g => g.Count());
        var trend = Enumerable.Range(0, TrendDays).Select(i => firstDay.AddDays(i))
            .Select(d => new TicketDay(d.ToString("yyyy-MM-dd"), created.GetValueOrDefault(d), closed.GetValueOrDefault(d)))
            .ToList();

        var resolved = recent.Where(t => t.ResolvedAt >= fromUtc).Select(t => (t.ResolvedAt!.Value - t.CreatedAt).TotalHours).ToList();

        var oldest = await open.OrderBy(t => t.AssignedTo == null ? 0 : 1).ThenBy(t => t.CreatedAt).Take(8)
            .Select(t => new OldestTicket(t.TicketId, t.Title, t.Status, t.IncidentPriority.Code, t.IncidentPriority.Name,
                t.AssignedToNavigation == null ? null : t.AssignedToNavigation.FirstName + " " + t.AssignedToNavigation.LastName,
                t.CreatedAt))
            .ToListAsync(ct);

        var warrantyLimit = today.AddDays(WarrantyDays);
        var warranties = await _context.AssetWarranties.AsNoTracking()
            .Where(w => !w.IsDeleted && !w.Asset.IsDeleted && w.Asset.AssetStatus.Code != AssetStatusCodes.DadoDeBaja
                && w.EndsOn >= today && w.EndsOn <= warrantyLimit)
            .Select(w => w.AssetId).Distinct().CountAsync(ct);

        var maintenanceLimit = nowUtc.AddDays(MaintenanceDays);
        var maintenance = await _context.MaintenanceRecords.AsNoTracking()
            .Where(m => !m.IsDeleted && m.PerformedAt == null && m.ScheduledAt != null
                && m.ScheduledAt >= nowUtc && m.ScheduledAt <= maintenanceLimit)
            .OrderBy(m => m.ScheduledAt).Take(8)
            .Select(m => new UpcomingMaintenance(m.MaintenanceRecordId, m.AssetId, m.Asset.InventoryCode, m.MaintenanceType.Name, m.ScheduledAt!.Value))
            .ToListAsync(ct);

        return new GetDashboardOperationsResponse(
            openCount, unassigned,
            created.GetValueOrDefault(today),
            created.Where(c => c.Key >= weekStart).Sum(c => c.Value),
            resolved.Count == 0 ? null : Math.Round(resolved.Average(), 1),
            byStatus, byPriority, trend, oldest, warranties, maintenance,
            TrendDays, WarrantyDays, MaintenanceDays, nowUtc);
    }

    private static string StatusName(string code) => code switch
    {
        TicketStatusCodes.Abierto => "Abierto",
        TicketStatusCodes.EnAtencion => "En atención",
        TicketStatusCodes.EsperandoUsuario => "Esperando al usuario",
        TicketStatusCodes.Resuelto => "Resuelto",
        TicketStatusCodes.Cerrado => "Cerrado",
        _ => "Cancelado",
    };
}
