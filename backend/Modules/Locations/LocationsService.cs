using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Authorization;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Deletion;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Modules.Locations;

public sealed class LocationsService
{
    private readonly TecnmInventarioDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditLogService _auditLog;
    private readonly ISoftDeleteAuditor _softDeleteAuditor;
    private readonly IRolePermissionService _rolePermissions;
    private readonly IValidationRunner _validation;
    private readonly ITransactionRunner _transactions;

    public LocationsService(
        TecnmInventarioDbContext context,
        ICurrentUserService currentUser,
        IAuditLogService auditLog,
        ISoftDeleteAuditor softDeleteAuditor,
        IRolePermissionService rolePermissions,
        IValidationRunner validation,
        ITransactionRunner transactions)
    {
        _context = context;
        _currentUser = currentUser;
        _auditLog = auditLog;
        _softDeleteAuditor = softDeleteAuditor;
        _rolePermissions = rolePermissions;
        _validation = validation;
        _transactions = transactions;
    }

    // Recorre hacia arriba hasta la raíz. La jerarquía institucional es poco
    // profunda (Edificio->Planta->Área->Rack, 4-5 niveles como máximo), así
    // que un loop simple es más claro que un CTE recursivo en SQL para este
    // alcance; se revisará si el volumen real algún día lo justifica.
    private async Task<IReadOnlyList<string>> BuildBreadcrumbAsync(
        Location location, CancellationToken ct)
    {
        var names = new List<string> { location.Name };
        var currentParentId = location.ParentLocationId;
        var guard = 0;

        while (currentParentId.HasValue && guard++ < 20)
        {
            var parent = await _context.Locations
                .FirstOrDefaultAsync(l => l.LocationId == currentParentId, ct);

            if (parent is null)
            {
                break;
            }

            names.Insert(0, parent.Name);
            currentParentId = parent.ParentLocationId;
        }

        return names;
    }

    private const string AssetsViewPermission = "assets.view";


    public async Task<CreateLocationResponse> CreateLocationAsync(
        CreateLocationCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        return await _transactions.RunAsync<CreateLocationResponse>(async () =>
        {
            var now = DateTime.UtcNow;

            var location = new Location
            {
                Code = command.Code.Trim(),
                Name = command.Name.Trim(),
                LocationTypeId = command.LocationTypeId,
                ParentLocationId = command.ParentLocationId,
                CreatedAt = now,
                UpdatedAt = now,
                CreatedBy = _currentUser.UserId,
                IsDeleted = false,
                Version = 1
            };

            _context.Locations.Add(location);
            await _context.SaveChangesAsync(cancellationToken);

            await _auditLog.LogAsync(
                tableName: "locations",
                recordId: location.LocationId,
                action: "INSERT",
                oldData: null,
                newData: new
                {
                    location.Code,
                    location.Name,
                    location.LocationTypeId,
                    location.ParentLocationId,
                    location.Version
                },
                cancellationToken);

            return new CreateLocationResponse(location.LocationId, location.Code, location.Version);

        }, cancellationToken);
    }


    public async Task<DeleteLocationResponse> DeleteLocationAsync(
        DeleteLocationCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        var location = await _context.Locations
            .FirstOrDefaultAsync(l => l.LocationId == command.LocationId, cancellationToken);

        if (location is null)
        {
            throw new KeyNotFoundException("La ubicación solicitada no existe.");
        }

        // E1/E4: "en uso" incluye referencias en cualquier estado (también
        // borradas lógicamente), por eso IgnoreQueryFilters en las
        // comprobaciones sobre entidades con is_deleted (Location, Asset,
        // BuildingSetting). AssetAssignment y AssetMovement no tienen
        // is_deleted -- son historial puro, no necesitan IgnoreQueryFilters.
        var hasChildren = await _context.Locations
            .IgnoreQueryFilters(["SoftDelete"])
            .AnyAsync(l => l.ParentLocationId == command.LocationId, cancellationToken);

        if (hasChildren)
        {
            throw new ReferenceInUseException(
                "No se puede eliminar la ubicación: tiene sub-ubicaciones registradas.");
        }

        var hasAssets = await _context.Assets
            .IgnoreQueryFilters(["SoftDelete"])
            .AnyAsync(a => a.CurrentLocationId == command.LocationId, cancellationToken);

        if (hasAssets)
        {
            throw new ReferenceInUseException(
                "No se puede eliminar la ubicación: tiene activos registrados.");
        }

        var hasAssignments = await _context.AssetAssignments
            .AnyAsync(a => a.LocationId == command.LocationId, cancellationToken);

        if (hasAssignments)
        {
            throw new ReferenceInUseException(
                "No se puede eliminar la ubicación: tiene asignaciones de activos registradas.");
        }

        var hasMovements = await _context.AssetMovements
            .AnyAsync(
                m => m.FromLocationId == command.LocationId || m.ToLocationId == command.LocationId,
                cancellationToken);

        if (hasMovements)
        {
            throw new ReferenceInUseException(
                "No se puede eliminar la ubicación: tiene movimientos de activos registrados.");
        }

        var hasBuildingSettings = await _context.BuildingSettings
            .IgnoreQueryFilters(["SoftDelete"])
            .AnyAsync(b => b.LocationId == command.LocationId, cancellationToken);

        if (hasBuildingSettings)
        {
            throw new ReferenceInUseException(
                "No se puede eliminar la ubicación: tiene configuraciones de edificio registradas.");
        }

        var beforeSnapshot = new
        {
            location.LocationId,
            location.Code,
            location.Name,
            location.LocationTypeId,
            location.ParentLocationId,
            location.CreatedAt,
            location.CreatedBy,
            location.Version
        };

        await _softDeleteAuditor.DeleteAsync(
            location,
            recordId: location.LocationId,
            expectedVersion: command.ExpectedVersion,
            tableName: "locations",
            snapshotBeforeDelete: beforeSnapshot,
            cancellationToken);

        return new DeleteLocationResponse(location.LocationId, true);

    }


    public async Task<GetLocationByIdResponse> GetLocationByIdAsync(
        GetLocationByIdQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        var location = await _context.Locations
            .Include(l => l.LocationType)
            .FirstOrDefaultAsync(l => l.LocationId == query.LocationId, cancellationToken);

        if (location is null)
        {
            throw new KeyNotFoundException("La ubicación solicitada no existe.");
        }

        var breadcrumb = await BuildBreadcrumbAsync(location, cancellationToken);

        return new GetLocationByIdResponse(
            location.LocationId, location.Code, location.Name,
            location.LocationType.Code, location.ParentLocationId, breadcrumb, location.Version);

    }


    public async Task<IReadOnlyList<GetLocationsResponse>> GetLocationsAsync(
        GetLocationsQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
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


    public async Task<UpdateLocationResponse> UpdateLocationAsync(
        UpdateLocationCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        return await _transactions.RunAsync<UpdateLocationResponse>(async () =>
        {
            var location = await _context.Locations
                .FirstOrDefaultAsync(l => l.LocationId == command.LocationId, cancellationToken);

            if (location is null)
            {
                throw new KeyNotFoundException("La ubicación solicitada no existe.");
            }

            // Concurrencia optimista antes del atajo de "sin cambios": una versión
            // vieja siempre es 409, aunque los datos enviados sean idénticos.
            if (location.Version != command.ExpectedVersion)
            {
                throw new DbUpdateConcurrencyException(
                    "La ubicación fue modificada por otro usuario mientras tanto.");
            }

            var name = command.Name.Trim();

            // Un PUT idéntico no genera UPDATE, ni sube Version, ni se audita.
            var current = (location.Name, location.LocationTypeId, location.ParentLocationId);
            var requested = (name, command.LocationTypeId, command.ParentLocationId);
            if (current == requested)
            {
                return new UpdateLocationResponse(location.LocationId, location.Version);
            }

            // Snapshot "antes" antes de mutar.
            var before = new
            {
                location.Code,
                location.Name,
                location.LocationTypeId,
                location.ParentLocationId,
                location.Version
            };

            _context.Entry(location).Property(l => l.Version).OriginalValue = command.ExpectedVersion;

            location.Name = name;
            location.LocationTypeId = command.LocationTypeId;
            location.ParentLocationId = command.ParentLocationId;
            location.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync(cancellationToken);
            await _context.Entry(location).ReloadAsync(cancellationToken);

            var after = new
            {
                location.Code,
                location.Name,
                location.LocationTypeId,
                location.ParentLocationId,
                location.Version
            };

            await _auditLog.LogAsync(
                tableName: "locations",
                recordId: location.LocationId,
                action: "UPDATE",
                oldData: before,
                newData: after,
                cancellationToken);

            return new UpdateLocationResponse(location.LocationId, location.Version);

        }, cancellationToken);
    }

}
