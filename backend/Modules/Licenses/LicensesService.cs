using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Deletion;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Pagination;
using TecnmInventario.Api.Common.Persistence;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Modules.Licenses;

namespace TecnmInventario.Api.Modules.Licenses;

public sealed class LicensesService
{
    private readonly TecnmInventarioDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditLogService _auditLog;
    private readonly ISoftDeleteAuditor _softDeleteAuditor;
    private readonly IValidationRunner _validation;
    private readonly ITransactionRunner _transactions;

    public LicensesService(
        TecnmInventarioDbContext context,
        ICurrentUserService currentUser,
        IAuditLogService auditLog,
        ISoftDeleteAuditor softDeleteAuditor,
        IValidationRunner validation,
        ITransactionRunner transactions)
    {
        _context = context;
        _currentUser = currentUser;
        _auditLog = auditLog;
        _softDeleteAuditor = softDeleteAuditor;
        _validation = validation;
        _transactions = transactions;
    }

    
    public async Task<AssignLicenseResponse> AssignLicenseAsync(
        AssignLicenseCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        return await _transactions.RunAsync<AssignLicenseResponse>(async () =>
        {
            // Regla 19: el activo es siempre el primer lock (una baja concurrente no se cuela).
            // Después la licencia: el conteo de "en uso" de abajo debe ser el definitivo.
            if (command.AssetId is long lockAssetId)
            {
                await AssetRowLock.LockForCheckAsync(_context, lockAssetId, cancellationToken);
            }
            await LicenseRules.LockAsync(_context, command.LicenseId, cancellationToken);

            var license = await _context.SoftwareLicenses
                .FirstOrDefaultAsync(l => l.LicenseId == command.LicenseId, cancellationToken)
                ?? throw new KeyNotFoundException("La licencia solicitada no existe.");

            if (license.ValidUntil < LicenseRules.Today)
            {
                throw new BusinessRuleViolationException(
                    $"La licencia venció el {license.ValidUntil:yyyy-MM-dd}; no se puede asignar.");
            }

            if (command.AssetId is long assetId)
            {
                var status = await _context.Assets
                    .Where(a => a.AssetId == assetId && !a.IsDeleted)
                    .Select(a => a.AssetStatus.Code)
                    .FirstOrDefaultAsync(cancellationToken)
                    ?? throw new KeyNotFoundException("El activo solicitado no existe.");
                if (status == AssetStatusCodes.DadoDeBaja)
                    throw new BusinessRuleViolationException("No se puede asignar una licencia a un activo dado de baja.");
                if (await _context.SoftwareLicenseAssignments.AnyAsync(
                        a => a.LicenseId == license.LicenseId && a.AssetId == assetId && a.EndedAt == null, cancellationToken))
                    throw new BusinessRuleViolationException("La licencia ya está asignada a este equipo.");
            }
            else
            {
                var userId = command.UserId!.Value;
                if (!await _context.AppUsers.AnyAsync(u => u.UserId == userId && !u.IsDeleted && u.Status == "activo", cancellationToken))
                    throw new BusinessRuleViolationException("La persona indicada no existe o no está activa.");
                if (await _context.SoftwareLicenseAssignments.AnyAsync(
                        a => a.LicenseId == license.LicenseId && a.UserId == userId && a.EndedAt == null, cancellationToken))
                    throw new BusinessRuleViolationException("La licencia ya está asignada a esta persona.");
            }

            var inUse = await LicenseRules.CountInUseAsync(_context, license.LicenseId, cancellationToken);
            if (license.QuantityPurchased is int quantity && inUse >= quantity)
            {
                throw new BusinessRuleViolationException(
                    $"No hay licencias disponibles: {inUse} de {quantity} en uso.");
            }

            var now = DateTime.UtcNow;
            var assignment = new SoftwareLicenseAssignment
            {
                LicenseId = license.LicenseId,
                AssetId = command.AssetId,
                UserId = command.AssetId is null ? command.UserId : null,
                AssignedAt = now,
                UpdatedAt = now,
                CreatedBy = _currentUser.UserId,
                Version = 1
            };

            _context.SoftwareLicenseAssignments.Add(assignment);
            await _context.SaveChangesAsync(cancellationToken);

            await _auditLog.LogAsync(
                tableName: "software_license_assignments",
                recordId: assignment.LicenseAssignmentId,
                action: "INSERT",
                oldData: null,
                newData: LicenseRules.Snapshot(assignment),
                cancellationToken);

            return new AssignLicenseResponse(
                assignment.LicenseAssignmentId, license.LicenseId, assignment.AssetId,
                inUse + 1, license.QuantityPurchased, assignment.Version, assignment.UserId);
    
        }, cancellationToken);
    }

    
    public async Task<CreateLicenseResponse> CreateLicenseAsync(
        CreateLicenseCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        return await _transactions.RunAsync<CreateLicenseResponse>(async () =>
        {
            var now = DateTime.UtcNow;
            var license = new SoftwareLicense
            {
                SoftwareId = command.SoftwareId,
                LicenseTypeId = command.LicenseTypeId,
                LicenseKey = LicenseRules.NullIfBlank(command.LicenseKey),
                QuantityPurchased = command.QuantityPurchased,
                ValidFrom = command.ValidFrom,
                ValidUntil = command.ValidUntil,
                SupplierId = command.SupplierId,
                Notes = LicenseRules.NullIfBlank(command.Notes),
                CreatedAt = now,
                UpdatedAt = now,
                CreatedBy = _currentUser.UserId,
                Version = 1
            };

            _context.SoftwareLicenses.Add(license);
            await _context.SaveChangesAsync(cancellationToken);

            await _auditLog.LogAsync(
                tableName: "software_licenses",
                recordId: license.LicenseId,
                action: "INSERT",
                oldData: null,
                newData: LicenseRules.Snapshot(license),
                cancellationToken);

            return new CreateLicenseResponse(license.LicenseId, license.SoftwareId, license.Version);
    
        }, cancellationToken);
    }

    
    public async Task<DeleteLicenseResponse> DeleteLicenseAsync(
        DeleteLicenseCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        return await _transactions.RunAsync<DeleteLicenseResponse>(async () =>
        {
            await LicenseRules.LockAsync(_context, command.LicenseId, cancellationToken);

            var license = await _context.SoftwareLicenses
                .FirstOrDefaultAsync(l => l.LicenseId == command.LicenseId, cancellationToken)
                ?? throw new KeyNotFoundException("La licencia solicitada no existe.");

            var inUse = await LicenseRules.CountInUseAsync(_context, license.LicenseId, cancellationToken);
            if (inUse > 0)
            {
                throw new BusinessRuleViolationException(
                    $"La licencia está asignada a {inUse} equipos. Libérelas antes de eliminarla.");
            }

            await _softDeleteAuditor.DeleteAsync(
                license,
                recordId: license.LicenseId,
                expectedVersion: command.ExpectedVersion,
                tableName: "software_licenses",
                snapshotBeforeDelete: LicenseRules.Snapshot(license),
                cancellationToken);

            return new DeleteLicenseResponse(license.LicenseId, true);
    
        }, cancellationToken);
    }

    
    public async Task<EndLicenseAssignmentResponse> EndLicenseAssignmentAsync(
        EndLicenseAssignmentCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        return await _transactions.RunAsync<EndLicenseAssignmentResponse>(async () =>
        {
            var assignment = await _context.SoftwareLicenseAssignments
                .FirstOrDefaultAsync(a => a.LicenseAssignmentId == command.LicenseAssignmentId, cancellationToken)
                ?? throw new KeyNotFoundException("La asignación solicitada no existe.");

            if (assignment.Version != command.ExpectedVersion)
            {
                throw new DbUpdateConcurrencyException("La asignación fue modificada por otro usuario mientras tanto.");
            }

            if (assignment.EndedAt is not null)
            {
                throw new BusinessRuleViolationException("La asignación ya fue liberada.");
            }

            var before = LicenseRules.Snapshot(assignment);

            _context.Entry(assignment).Property(a => a.Version).OriginalValue = command.ExpectedVersion;
            assignment.EndedAt = DateTime.UtcNow;
            assignment.UpdatedBy = _currentUser.UserId;

            // UpdatedAt y Version los actualiza el trigger touch_version.
            await _context.SaveChangesAsync(cancellationToken);
            await _context.Entry(assignment).ReloadAsync(cancellationToken);

            await _auditLog.LogAsync(
                tableName: "software_license_assignments",
                recordId: assignment.LicenseAssignmentId,
                action: "UPDATE",
                oldData: before,
                newData: LicenseRules.Snapshot(assignment),
                cancellationToken);

            return new EndLicenseAssignmentResponse(
                assignment.LicenseAssignmentId, assignment.EndedAt!.Value, assignment.Version);
    
        }, cancellationToken);
    }

    
    public async Task<PagedResult<GetLicenseAssignmentsResponse>> GetLicenseAssignmentsAsync(
        GetLicenseAssignmentsQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        if (!await _context.SoftwareLicenses.AnyAsync(l => l.LicenseId == query.LicenseId, cancellationToken))
        {
            throw new KeyNotFoundException("La licencia solicitada no existe.");
        }

        var assignments = _context.SoftwareLicenseAssignments.AsNoTracking()
            .Where(a => a.LicenseId == query.LicenseId);

        if (query.OnlyActive)
        {
            assignments = assignments.Where(a => a.EndedAt == null);
        }

        var totalCount = await assignments.CountAsync(cancellationToken);

        var items = await assignments
            .OrderBy(a => a.EndedAt != null).ThenByDescending(a => a.AssignedAt)
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(a => new GetLicenseAssignmentsResponse(
                a.LicenseAssignmentId,
                a.AssetId,
                a.Asset != null ? a.Asset.InventoryCode : null,
                a.Asset != null ? a.Asset.Hostname : null,
                a.Asset != null && a.Asset.CurrentLocation != null ? a.Asset.CurrentLocation.Name : null,
                a.UserId,
                a.User != null ? a.User.FirstName + " " + a.User.LastName : null,
                a.User != null ? a.User.Username : null,
                a.AssignedAt,
                a.EndedAt,
                a.Version))
            .ToListAsync(cancellationToken);

        return new PagedResult<GetLicenseAssignmentsResponse>(items, query.PageNumber, query.PageSize, totalCount);
    
    }

    
    public async Task<GetLicenseByIdResponse> GetLicenseByIdAsync(
        GetLicenseByIdQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        var l = await _context.SoftwareLicenses.AsNoTracking()
            .Where(x => x.LicenseId == query.LicenseId)
            .Select(x => new
            {
                x.LicenseId,
                x.SoftwareId,
                SoftwareName = x.Software.Name,
                SoftwareVendor = x.Software.Vendor,
                x.LicenseTypeId,
                LicenseTypeCode = x.LicenseType.Code,
                LicenseTypeName = x.LicenseType.Name,
                x.LicenseKey,
                x.QuantityPurchased,
                InUse = x.SoftwareLicenseAssignments.Count(a => a.EndedAt == null),
                x.ValidFrom,
                x.ValidUntil,
                x.SupplierId,
                SupplierName = x.Supplier != null ? x.Supplier.Name : null,
                x.Notes,
                x.CreatedAt,
                x.UpdatedAt,
                x.Version
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("La licencia solicitada no existe.");

        return new GetLicenseByIdResponse(
            l.LicenseId, l.SoftwareId, l.SoftwareName, l.SoftwareVendor,
            l.LicenseTypeId, l.LicenseTypeCode, l.LicenseTypeName,
            LicenseRules.Mask(l.LicenseKey),
            l.QuantityPurchased, l.InUse, l.QuantityPurchased - l.InUse,
            l.ValidFrom, l.ValidUntil, l.ValidUntil < LicenseRules.Today,
            l.SupplierId, l.SupplierName, l.Notes, l.CreatedAt, l.UpdatedAt, l.Version);
    
    }

    
    public async Task<PagedResult<GetLicensesResponse>> GetLicensesAsync(
        GetLicensesQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        var today = LicenseRules.Today;
        var licenses = _context.SoftwareLicenses.AsNoTracking();

        if (query.SoftwareId is not null)
        {
            licenses = licenses.Where(l => l.SoftwareId == query.SoftwareId);
        }

        if (query.ExpiringInDays is not null)
        {
            var limit = today.AddDays(query.ExpiringInDays.Value);
            licenses = licenses.Where(l => l.ValidUntil != null && l.ValidUntil >= today && l.ValidUntil <= limit);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            licenses = licenses.Where(l => l.Software.Name.ToLower().Contains(term));
        }

        var totalCount = await licenses.CountAsync(cancellationToken);

        var rows = await licenses
            .OrderBy(l => l.ValidUntil == null).ThenBy(l => l.ValidUntil).ThenBy(l => l.LicenseId)
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(l => new
            {
                l.LicenseId,
                l.SoftwareId,
                SoftwareName = l.Software.Name,
                SoftwareVendor = l.Software.Vendor,
                LicenseTypeCode = l.LicenseType.Code,
                LicenseTypeName = l.LicenseType.Name,
                l.QuantityPurchased,
                InUse = l.SoftwareLicenseAssignments.Count(a => a.EndedAt == null),
                l.ValidFrom,
                l.ValidUntil,
                SupplierName = l.Supplier != null ? l.Supplier.Name : null,
                l.Version
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(r => new GetLicensesResponse(
                r.LicenseId, r.SoftwareId, r.SoftwareName, r.SoftwareVendor,
                r.LicenseTypeCode, r.LicenseTypeName, r.QuantityPurchased, r.InUse,
                r.QuantityPurchased - r.InUse,
                r.ValidFrom, r.ValidUntil, r.ValidUntil < today, r.SupplierName, r.Version))
            .ToList();

        return new PagedResult<GetLicensesResponse>(items, query.PageNumber, query.PageSize, totalCount);
    
    }

    
    public async Task<UpdateLicenseResponse> UpdateLicenseAsync(
        UpdateLicenseCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        return await _transactions.RunAsync<UpdateLicenseResponse>(async () =>
        {
            await LicenseRules.LockAsync(_context, command.LicenseId, cancellationToken);

            var license = await _context.SoftwareLicenses
                .FirstOrDefaultAsync(l => l.LicenseId == command.LicenseId, cancellationToken)
                ?? throw new KeyNotFoundException("La licencia solicitada no existe.");

            if (license.Version != command.ExpectedVersion)
            {
                throw new DbUpdateConcurrencyException("La licencia fue modificada por otro usuario mientras tanto.");
            }

            var key = command.LicenseKey is null ? license.LicenseKey : LicenseRules.NullIfBlank(command.LicenseKey);
            var notes = LicenseRules.NullIfBlank(command.Notes);

            var current = (license.LicenseTypeId, license.LicenseKey, license.QuantityPurchased,
                license.ValidFrom, license.ValidUntil, license.SupplierId, license.Notes);
            var requested = (command.LicenseTypeId, key, command.QuantityPurchased,
                command.ValidFrom, command.ValidUntil, command.SupplierId, notes);
            if (current == requested)
            {
                return new UpdateLicenseResponse(license.LicenseId, license.Version);
            }

            if (command.QuantityPurchased is int quantity)
            {
                var inUse = await LicenseRules.CountInUseAsync(_context, license.LicenseId, cancellationToken);
                if (quantity < inUse)
                {
                    throw new BusinessRuleViolationException(
                        $"La licencia está asignada a {inUse} equipos; la cantidad no puede ser menor. " +
                        "Libere asignaciones antes de reducirla.");
                }
            }

            var before = LicenseRules.Snapshot(license);

            _context.Entry(license).Property(l => l.Version).OriginalValue = command.ExpectedVersion;
            license.LicenseTypeId = command.LicenseTypeId;
            license.LicenseKey = key;
            license.QuantityPurchased = command.QuantityPurchased;
            license.ValidFrom = command.ValidFrom;
            license.ValidUntil = command.ValidUntil;
            license.SupplierId = command.SupplierId;
            license.Notes = notes;
            license.UpdatedBy = _currentUser.UserId;

            // UpdatedAt y Version los actualiza el trigger touch_version.
            await _context.SaveChangesAsync(cancellationToken);
            await _context.Entry(license).ReloadAsync(cancellationToken);

            await _auditLog.LogAsync(
                tableName: "software_licenses",
                recordId: license.LicenseId,
                action: "UPDATE",
                oldData: before,
                newData: LicenseRules.Snapshot(license),
                cancellationToken);

            return new UpdateLicenseResponse(license.LicenseId, license.Version);
    
        }, cancellationToken);
    }

}
