using Microsoft.EntityFrameworkCore;
using SoftwareEntity = TecnmInventario.Api.Core.Entities.Software;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Deletion;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Pagination;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Modules.Software;

namespace TecnmInventario.Api.Modules.Software;

public sealed class SoftwareService
{
    private readonly TecnmInventarioDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditLogService _auditLog;
    private readonly ISoftDeleteAuditor _softDeleteAuditor;
    private readonly IValidationRunner _validation;
    private readonly ITransactionRunner _transactions;

    public SoftwareService(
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

    
    public async Task<CreateSoftwareResponse> CreateSoftwareAsync(
        CreateSoftwareCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        return await _transactions.RunAsync<CreateSoftwareResponse>(async () =>
        {
            var now = DateTime.UtcNow;
            var software = new SoftwareEntity
            {
                Name = command.Name.Trim(),
                Vendor = SoftwareNames.NullIfBlank(command.Vendor),
                SoftwareTypeId = command.SoftwareTypeId,
                CreatedAt = now,
                UpdatedAt = now,
                CreatedBy = _currentUser.UserId,
                Version = 1
            };

            _context.Softwares.Add(software);
            await _context.SaveChangesAsync(cancellationToken);

            await _auditLog.LogAsync(
                tableName: "software",
                recordId: software.SoftwareId,
                action: "INSERT",
                oldData: null,
                newData: new { software.Name, software.Vendor, software.SoftwareTypeId, software.Version },
                cancellationToken);

            return new CreateSoftwareResponse(software.SoftwareId, software.Name, software.Vendor, software.Version);
    
        }, cancellationToken);
    }

    
    public async Task<DeleteSoftwareResponse> DeleteSoftwareAsync(
        DeleteSoftwareCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        return await _transactions.RunAsync<DeleteSoftwareResponse>(async () =>
        {
            var software = await _context.Softwares
                .FirstOrDefaultAsync(s => s.SoftwareId == command.SoftwareId, cancellationToken)
                ?? throw new KeyNotFoundException("El programa solicitado no existe.");

            if (await _context.SoftwareLicenses.AnyAsync(l => l.SoftwareId == software.SoftwareId, cancellationToken))
            {
                throw new BusinessRuleViolationException(
                    "El programa tiene licencias registradas. Elimínelas antes de borrar el programa.");
            }

            if (await _context.AssetSoftwares.AnyAsync(
                    i => i.SoftwareId == software.SoftwareId && i.IsCurrent && !i.IsDeleted, cancellationToken))
            {
                throw new BusinessRuleViolationException(
                    "El programa sigue instalado en uno o más equipos. Desinstálelo antes de borrarlo.");
            }

            await _softDeleteAuditor.DeleteAsync(
                software,
                recordId: software.SoftwareId,
                expectedVersion: command.ExpectedVersion,
                tableName: "software",
                snapshotBeforeDelete: new
                {
                    software.SoftwareId, software.Name, software.Vendor, software.SoftwareTypeId,
                    software.CreatedAt, software.CreatedBy, software.Version
                },
                cancellationToken);

            return new DeleteSoftwareResponse(software.SoftwareId, true);
    
        }, cancellationToken);
    }

    
    public async Task<PagedResult<GetSoftwareResponse>> GetSoftwareAsync(
        GetSoftwareQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        var software = _context.Softwares.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            software = software.Where(s =>
                s.Name.ToLower().Contains(term) || (s.Vendor != null && s.Vendor.ToLower().Contains(term)));
        }

        if (query.SoftwareTypeId is not null)
        {
            software = software.Where(s => s.SoftwareTypeId == query.SoftwareTypeId);
        }

        var totalCount = await software.CountAsync(cancellationToken);

        var items = await software
            .OrderBy(s => s.Name).ThenBy(s => s.Vendor)
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(s => new GetSoftwareResponse(
                s.SoftwareId,
                s.Name,
                s.Vendor,
                s.SoftwareTypeId,
                s.SoftwareType != null ? s.SoftwareType.Name : null,
                s.SoftwareLicenses.Count(),
                s.AssetSoftwares.Count(i => i.IsCurrent && !i.IsDeleted),
                s.Version))
            .ToListAsync(cancellationToken);

        return new PagedResult<GetSoftwareResponse>(items, query.PageNumber, query.PageSize, totalCount);
    
    }

    
    public async Task<UpdateSoftwareResponse> UpdateSoftwareAsync(
        UpdateSoftwareCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        return await _transactions.RunAsync<UpdateSoftwareResponse>(async () =>
        {
            var software = await _context.Softwares
                .FirstOrDefaultAsync(s => s.SoftwareId == command.SoftwareId, cancellationToken)
                ?? throw new KeyNotFoundException("El programa solicitado no existe.");

            // Versión vieja siempre es 409, aunque los datos sean idénticos.
            if (software.Version != command.ExpectedVersion)
            {
                throw new DbUpdateConcurrencyException("El programa fue modificado por otro usuario mientras tanto.");
            }

            var name = command.Name.Trim();
            var vendor = SoftwareNames.NullIfBlank(command.Vendor);

            // Un PUT idéntico no genera UPDATE ni auditoría.
            if ((software.Name, software.Vendor, software.SoftwareTypeId) == (name, vendor, command.SoftwareTypeId))
            {
                return new UpdateSoftwareResponse(software.SoftwareId, software.Name, software.Vendor, software.Version);
            }

            var before = new { software.Name, software.Vendor, software.SoftwareTypeId, software.Version };

            _context.Entry(software).Property(s => s.Version).OriginalValue = command.ExpectedVersion;
            software.Name = name;
            software.Vendor = vendor;
            software.SoftwareTypeId = command.SoftwareTypeId;
            software.UpdatedBy = _currentUser.UserId;

            // UpdatedAt y Version los actualiza el trigger touch_version.
            await _context.SaveChangesAsync(cancellationToken);
            await _context.Entry(software).ReloadAsync(cancellationToken);

            await _auditLog.LogAsync(
                tableName: "software",
                recordId: software.SoftwareId,
                action: "UPDATE",
                oldData: before,
                newData: new { software.Name, software.Vendor, software.SoftwareTypeId, software.Version },
                cancellationToken);

            return new UpdateSoftwareResponse(software.SoftwareId, software.Name, software.Vendor, software.Version);
    
        }, cancellationToken);
    }

}
