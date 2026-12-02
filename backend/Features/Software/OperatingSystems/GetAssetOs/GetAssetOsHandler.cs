using Mediator;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Features.Software.OperatingSystems.GetAssetOs;

public sealed class GetAssetOsHandler : IQueryHandler<GetAssetOsQuery, IReadOnlyList<GetAssetOsResponse>>
{
    private readonly TecnmInventarioDbContext _context;

    public GetAssetOsHandler(TecnmInventarioDbContext context)
    {
        _context = context;
    }

    public async ValueTask<IReadOnlyList<GetAssetOsResponse>> Handle(GetAssetOsQuery query, CancellationToken cancellationToken)
    {
        if (!await _context.Assets.AnyAsync(a => a.AssetId == query.AssetId, cancellationToken))
            throw new KeyNotFoundException("El activo solicitado no existe.");

        return await _context.AssetOsHistories
            .AsNoTracking()
            .Where(o => o.AssetId == query.AssetId && (query.IncludeHistory || o.IsCurrent))
            .OrderByDescending(o => o.IsCurrent).ThenByDescending(o => o.InstalledAt).ThenByDescending(o => o.AssetOsHistoryId)
            .Select(o => new GetAssetOsResponse(o.AssetOsHistoryId, o.OsName, o.OsVersion, o.InstalledAt, o.IsCurrent, o.Version))
            .ToListAsync(cancellationToken);
    }
}
