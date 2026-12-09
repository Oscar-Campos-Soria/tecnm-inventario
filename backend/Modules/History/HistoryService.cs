using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Pagination;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Modules.History;

namespace TecnmInventario.Api.Modules.History;

public sealed class HistoryService
{
    private readonly TecnmInventarioDbContext _context;
    private readonly IValidationRunner _validation;
    private readonly ITransactionRunner _transactions;

    public HistoryService(
        TecnmInventarioDbContext context,
        IValidationRunner validation,
        ITransactionRunner transactions)
    {
        _context = context;
        _validation = validation;
        _transactions = transactions;
    }

    private const int MaxEvents = 200;

    
    public async Task<IReadOnlyList<AuditLogItem>> GetAssetTimelineAsync(
        GetAssetTimelineQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        // Regla 20: el historial siempre se ve, también el de un activo borrado (creado por error).
        if (!await _context.Assets.IgnoreQueryFilters(["SoftDelete"]).AnyAsync(a => a.AssetId == query.AssetId, cancellationToken))
            throw new KeyNotFoundException("El activo solicitado no existe.");

        var idText = query.AssetId.ToString();

        // Vista v_asset_timeline_refs (snapshots con clave "AssetId" en PascalCase).
        return await _context.AuditLogs
            .Where(l => _context.AssetTimelineRefs.Any(r => r.AuditLogId == l.AuditLogId && r.AssetKey == idText))
            .AsNoTracking()
            .OrderByDescending(l => l.AuditLogId)
            .Take(MaxEvents)
            .Select(l => new AuditLogItem(
                l.AuditLogId, l.TableName, l.RecordId, l.Action, l.PerformedBy,
                l.PerformedByNavigation != null ? l.PerformedByNavigation.Username : null,
                l.PerformedAt, l.OldData, l.NewData))
            .ToListAsync(cancellationToken);
    
    }

    
    public async Task<PagedResult<AuditLogItem>> GetAuditLogAsync(
        GetAuditLogQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        var logs = _context.AuditLogs.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.TableName))
        {
            var table = query.TableName.Trim();
            logs = logs.Where(l => l.TableName == table);
        }
        if (query.RecordId.HasValue)
        {
            var recordId = query.RecordId.Value;
            logs = logs.Where(l => l.RecordId == recordId);
        }
        if (query.UserId.HasValue)
        {
            var userId = query.UserId.Value;
            logs = logs.Where(l => l.PerformedBy == userId);
        }
        if (query.From.HasValue)
        {
            var from = query.From.Value.ToUniversalTime();
            logs = logs.Where(l => l.PerformedAt >= from);
        }
        if (query.To.HasValue)
        {
            var to = query.To.Value.ToUniversalTime();
            logs = logs.Where(l => l.PerformedAt <= to);
        }

        var total = await logs.CountAsync(cancellationToken);
        var items = await logs
            .OrderByDescending(l => l.AuditLogId)
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(l => new AuditLogItem(
                l.AuditLogId, l.TableName, l.RecordId, l.Action, l.PerformedBy,
                l.PerformedByNavigation != null ? l.PerformedByNavigation.Username : null,
                l.PerformedAt, l.OldData, l.NewData))
            .ToListAsync(cancellationToken);

        return new PagedResult<AuditLogItem>(items, query.PageNumber, query.PageSize, total);
    
    }

    
    public async Task<IReadOnlyList<string>> GetAuditTablesAsync(
        GetAuditTablesQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        return await _context.AuditLogs.AsNoTracking()
            .Select(l => l.TableName).Distinct().OrderBy(t => t)
            .ToListAsync(cancellationToken);
    
    }

}
