using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Modules.Catalogs;

public sealed class CatalogsService
{
    private readonly TecnmInventarioDbContext _context;
    private readonly IValidationRunner _validation;
    private readonly ITransactionRunner _transactions;

    public CatalogsService(
        TecnmInventarioDbContext context,
        IValidationRunner validation,
        ITransactionRunner transactions)
    {
        _context = context;
        _validation = validation;
        _transactions = transactions;
    }


    public async Task<GetCatalogsResponse> GetCatalogsAsync(
        GetCatalogsQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        // Catálogos pequeños y sin filtro global de borrado lógico: se excluyen a mano.
        // Consultas secuenciales a propósito: un DbContext no admite operaciones concurrentes.
        var assetTypes = await _context.AssetTypes.AsNoTracking()
            .Where(x => !x.IsDeleted).OrderBy(x => x.Name)
            .Select(x => new CatalogItem(x.AssetTypeId, x.Code, x.Name))
            .ToListAsync(cancellationToken);

        // Estados de activo e incidente: orden del ciclo de vida, no alfabético.
        var assetStatuses = await _context.AssetStatuses.AsNoTracking()
            .Where(x => !x.IsDeleted).OrderBy(x => x.AssetStatusId)
            .Select(x => new CatalogItem(x.AssetStatusId, x.Code, x.Name))
            .ToListAsync(cancellationToken);

        var locationTypes = await _context.LocationTypes.AsNoTracking()
            .Where(x => !x.IsDeleted).OrderBy(x => x.Name)
            .Select(x => new CatalogItem(x.LocationTypeId, x.Code, x.Name))
            .ToListAsync(cancellationToken);

        var incidentTypes = await _context.IncidentTypes.AsNoTracking()
            .Where(x => !x.IsDeleted).OrderBy(x => x.Name)
            .Select(x => new CatalogItem(x.IncidentTypeId, x.Code, x.Name))
            .ToListAsync(cancellationToken);

        var incidentPriorities = await _context.IncidentPriorities.AsNoTracking()
            .Where(x => !x.IsDeleted).OrderBy(x => x.IncidentPriorityId)
            .Select(x => new CatalogItem(x.IncidentPriorityId, x.Code, x.Name))
            .ToListAsync(cancellationToken);

        var incidentStatuses = await _context.IncidentStatuses.AsNoTracking()
            .Where(x => !x.IsDeleted).OrderBy(x => x.IncidentStatusId)
            .Select(x => new CatalogItem(x.IncidentStatusId, x.Code, x.Name))
            .ToListAsync(cancellationToken);

        var maintenanceTypes = await _context.MaintenanceTypes.AsNoTracking()
            .Where(x => !x.IsDeleted).OrderBy(x => x.Name)
            .Select(x => new CatalogItem(x.MaintenanceTypeId, x.Code, x.Name))
            .ToListAsync(cancellationToken);

        var movementReasons = await _context.MovementReasons.AsNoTracking()
            .Where(x => !x.IsDeleted).OrderBy(x => x.Name)
            .Select(x => new CatalogItem(x.MovementReasonId, x.Code, x.Name))
            .ToListAsync(cancellationToken);

        var assignmentTypes = await _context.AssignmentTypes.AsNoTracking()
            .Where(x => !x.IsDeleted).OrderBy(x => x.Name)
            .Select(x => new CatalogItem(x.AssignmentTypeId, x.Code, x.Name))
            .ToListAsync(cancellationToken);

        var componentTypes = await _context.ComponentTypes.AsNoTracking()
            .Where(x => !x.IsDeleted).OrderBy(x => x.Name)
            .Select(x => new CatalogItem(x.ComponentTypeId, x.Code, x.Name))
            .ToListAsync(cancellationToken);

        var disposalReasons = await _context.DisposalReasons.AsNoTracking()
            .Where(x => !x.IsDeleted).OrderBy(x => x.Name)
            .Select(x => new CatalogItem(x.DisposalReasonId, x.Code, x.Name))
            .ToListAsync(cancellationToken);

        var softwareTypes = await _context.SoftwareTypes.AsNoTracking()
            .Where(x => !x.IsDeleted).OrderBy(x => x.Name)
            .Select(x => new CatalogItem(x.SoftwareTypeId, x.Code, x.Name))
            .ToListAsync(cancellationToken);

        var licenseTypes = await _context.LicenseTypes.AsNoTracking()
            .Where(x => !x.IsDeleted).OrderBy(x => x.Name)
            .Select(x => new CatalogItem(x.LicenseTypeId, x.Code, x.Name))
            .ToListAsync(cancellationToken);

        // Orden de alta (seed), no alfabético: "Otro" queda al final.
        var ticketCategories = await _context.TicketCategories.AsNoTracking()
            .Where(x => !x.IsDeleted).OrderBy(x => x.TicketCategoryId)
            .Select(x => new CatalogItem(x.TicketCategoryId, x.Code, x.Name))
            .ToListAsync(cancellationToken);

        return new GetCatalogsResponse(
            assetTypes, assetStatuses, locationTypes, incidentTypes, incidentPriorities,
            incidentStatuses, maintenanceTypes, movementReasons, assignmentTypes,
            componentTypes, disposalReasons, softwareTypes, licenseTypes, ticketCategories);

    }


    public async Task<IReadOnlyList<GetManufacturersResponse>> GetManufacturersAsync(
        GetManufacturersQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        return await _context.Manufacturers.AsNoTracking()
            .Where(m => !m.IsDeleted)
            .OrderBy(m => m.Name)
            .Select(m => new GetManufacturersResponse(m.ManufacturerId, m.Name))
            .ToListAsync(cancellationToken);

    }


    public async Task<IReadOnlyList<GetModelsByManufacturerResponse>> GetModelsByManufacturerAsync(
        GetModelsByManufacturerQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        var manufacturerExists = await _context.Manufacturers
            .AnyAsync(m => m.ManufacturerId == query.ManufacturerId && !m.IsDeleted, cancellationToken);

        if (!manufacturerExists)
        {
            throw new KeyNotFoundException("El fabricante solicitado no existe.");
        }

        var models = _context.Models.AsNoTracking()
            .Where(m => m.ManufacturerId == query.ManufacturerId && !m.IsDeleted);

        // Con filtro por tipo de activo solo salen los modelos de ese tipo (comparación estricta).
        if (query.AssetTypeId.HasValue)
        {
            var assetTypeId = query.AssetTypeId.Value;
            models = models.Where(m => m.AssetTypeId == assetTypeId);
        }

        return await models
            .OrderBy(m => m.ModelName)
            .Select(m => new GetModelsByManufacturerResponse(m.ModelId, m.ModelName, m.AssetTypeId))
            .ToListAsync(cancellationToken);

    }

}
