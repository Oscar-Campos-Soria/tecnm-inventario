using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using TecnmInventario.Api.Common.Pdf;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Features.Dashboard.GetHistory;

/// <summary>
/// Serie mensual para las gráficas del panel. Se traen solo las fechas de la ventana y se agrupan
/// en memoria por mes local (México): EF no traduce AT TIME ZONE y el volumen anual es chico.
/// Cache de 60 s, como el resumen. Lo borrado por error (is_deleted) no cuenta: lo oculta el filtro.
/// </summary>
public sealed class GetDashboardHistoryHandler : IQueryHandler<GetDashboardHistoryQuery, GetDashboardHistoryResponse>
{
    private static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(60);

    private readonly TecnmInventarioDbContext _context;
    private readonly IMemoryCache _cache;
    private readonly TimeProvider _timeProvider;

    public GetDashboardHistoryHandler(TecnmInventarioDbContext context, IMemoryCache cache, TimeProvider timeProvider)
    {
        _context = context;
        _cache = cache;
        _timeProvider = timeProvider;
    }

    public async ValueTask<GetDashboardHistoryResponse> Handle(GetDashboardHistoryQuery query, CancellationToken cancellationToken)
    {
        var key = $"dashboard:history:{query.Months}";
        if (_cache.TryGetValue(key, out GetDashboardHistoryResponse? cached) && cached is not null)
        {
            return cached;
        }

        var nowLocal = PdfLayout.MexicoTime(_timeProvider.GetUtcNow().UtcDateTime);
        var firstMonth = new DateOnly(nowLocal.Year, nowLocal.Month, 1).AddMonths(-(query.Months - 1));
        // Un día de margen en UTC: el mes local se decide abajo, fila por fila.
        var fromUtc = firstMonth.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(-1);

        var assets = await _context.Assets.Where(a => a.CreatedAt >= fromUtc).Select(a => a.CreatedAt).ToListAsync(cancellationToken);
        var incidents = await _context.Incidents.Where(i => i.ReportedAt >= fromUtc).Select(i => i.ReportedAt).ToListAsync(cancellationToken);
        var tickets = await _context.Tickets.Where(t => t.CreatedAt >= fromUtc).Select(t => t.CreatedAt).ToListAsync(cancellationToken);
        var disposals = await _context.AssetDisposals.Where(d => d.DisposedAt >= firstMonth).Select(d => d.DisposedAt).ToListAsync(cancellationToken);

        static string MonthOf(DateTime utc) => PdfLayout.MexicoTime(utc).ToString("yyyy-MM");

        var months = Enumerable.Range(0, query.Months).Select(i => firstMonth.AddMonths(i).ToString("yyyy-MM")).ToList();
        var createdBy = assets.GroupBy(MonthOf).ToDictionary(g => g.Key, g => g.Count());
        var incidentsBy = incidents.GroupBy(MonthOf).ToDictionary(g => g.Key, g => g.Count());
        var ticketsBy = tickets.GroupBy(MonthOf).ToDictionary(g => g.Key, g => g.Count());
        var disposedBy = disposals.GroupBy(d => d.ToString("yyyy-MM")).ToDictionary(g => g.Key, g => g.Count());

        var result = new GetDashboardHistoryResponse(months.Select(m => new DashboardMonth(
            m,
            createdBy.GetValueOrDefault(m),
            disposedBy.GetValueOrDefault(m),
            incidentsBy.GetValueOrDefault(m),
            ticketsBy.GetValueOrDefault(m))).ToList());

        _cache.Set(key, result, CacheFor);
        return result;
    }
}
