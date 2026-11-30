using Mediator;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Authorization;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Features.Locations.GetLocations;

public sealed class GetLocationsHandler : IQueryHandler<GetLocationsQuery, IReadOnlyList<GetLocationsResponse>>
{
    private const string AssetsViewPermission = "assets.view";

    private readonly TecnmInventarioDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IRolePermissionService _rolePermissions;

    public GetLocationsHandler(
        TecnmInventarioDbContext context, ICurrentUserService currentUser, IRolePermissionService rolePermissions)
    {
        _context = context;
        _currentUser = currentUser;
        _rolePermissions = rolePermissions;
    }

    public async ValueTask<IReadOnlyList<GetLocationsResponse>> Handle(
        GetLocationsQuery query, CancellationToken cancellationToken)
    {
        // Sin paginar a propósito: el catálogo de ubicaciones de un plantel
        // es acotado (decenas/pocos cientos de filas); el frontend arma el
        // árbol/breadcrumb del lado del cliente a partir de ParentLocationId.
        var locations = await _context.Locations
            .OrderBy(l => l.Code)
            .Select(l => new GetLocationsResponse(
                l.LocationId, l.Code, l.Name, l.LocationType.Code, l.ParentLocationId, l.Version))
            .ToListAsync(cancellationToken);

        // locations.view lo tienen todos los roles; los conteos de activos solo quien puede ver el inventario.
        var roleCode = _currentUser.RoleCode;
        if (string.IsNullOrEmpty(roleCode)
            || !await _rolePermissions.UserHasPermissionAsync(_currentUser.UserId, roleCode, AssetsViewPermission, cancellationToken))
            return locations;

        var counts = await _context.Assets
            .Where(a => a.CurrentLocationId != null && a.AssetStatus.Code != AssetStatusCodes.DadoDeBaja)
            .GroupBy(a => a.CurrentLocationId!.Value)
            .Select(g => new
            {
                LocationId = g.Key,
                Total = g.Count(),
                Attention = g.Count(a => a.AssetStatus.Code == AssetStatusCodes.ConFalla
                    || a.AssetStatus.Code == AssetStatusCodes.EnMantenimiento),
            })
            .ToDictionaryAsync(c => c.LocationId, cancellationToken);

        return locations
            .Select(l => counts.TryGetValue(l.LocationId, out var c)
                ? l with { AssetCount = c.Total, AttentionCount = c.Attention }
                : l with { AssetCount = 0, AttentionCount = 0 })
            .ToList();
    }
}
