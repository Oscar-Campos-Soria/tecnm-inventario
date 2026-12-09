using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Deletion;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Modules.Warranties;

public sealed class WarrantiesService
{
    private readonly TecnmInventarioDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditLogService _auditLog;
    private readonly ISoftDeleteAuditor _softDeleteAuditor;
    private readonly IValidationRunner _validation;
    private readonly ITransactionRunner _transactions;

    public WarrantiesService(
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

    
    public async Task<CreateAssetWarrantyResponse> CreateAssetWarrantyAsync(
        CreateAssetWarrantyCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        return await _transactions.RunAsync<CreateAssetWarrantyResponse>(async () =>
        {
            var now = DateTime.UtcNow;

            var warranty = new AssetWarranty
            {
                AssetId = command.AssetId,
                SupplierId = command.SupplierId,
                WarrantyNumber = string.IsNullOrWhiteSpace(command.WarrantyNumber) ? null : command.WarrantyNumber.Trim(),
                StartsOn = command.StartsOn,
                EndsOn = command.EndsOn,
                Coverage = command.Coverage,
                Terms = command.Terms,
                CreatedAt = now,
                UpdatedAt = now,
                CreatedBy = _currentUser.UserId,
                IsDeleted = false,
                Version = 1
            };

            _context.AssetWarranties.Add(warranty);
            await _context.SaveChangesAsync(cancellationToken);

            await _auditLog.LogAsync(
                tableName: "asset_warranties",
                recordId: warranty.WarrantyId,
                action: "INSERT",
                oldData: null,
                newData: new
                {
                    warranty.AssetId,
                    warranty.SupplierId,
                    warranty.WarrantyNumber,
                    warranty.StartsOn,
                    warranty.EndsOn,
                    warranty.Coverage,
                    warranty.Terms,
                    warranty.Version
                },
                cancellationToken);

            return new CreateAssetWarrantyResponse(warranty.WarrantyId, warranty.AssetId, warranty.Version);
    
        }, cancellationToken);
    }

    
    public async Task<DeleteAssetWarrantyResponse> DeleteAssetWarrantyAsync(
        DeleteAssetWarrantyCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        var warranty = await _context.AssetWarranties
            .FirstOrDefaultAsync(w => w.WarrantyId == command.WarrantyId, cancellationToken);

        if (warranty is null)
        {
            throw new KeyNotFoundException("La garantía solicitada no existe.");
        }

        var beforeSnapshot = new
        {
            warranty.WarrantyId,
            warranty.AssetId,
            warranty.SupplierId,
            warranty.WarrantyNumber,
            warranty.StartsOn,
            warranty.EndsOn,
            warranty.CreatedAt,
            warranty.CreatedBy,
            warranty.Version
        };

        await _softDeleteAuditor.DeleteAsync(
            warranty,
            recordId: warranty.WarrantyId,
            expectedVersion: command.ExpectedVersion,
            tableName: "asset_warranties",
            snapshotBeforeDelete: beforeSnapshot,
            cancellationToken);

        return new DeleteAssetWarrantyResponse(warranty.WarrantyId, true);
    
    }

    
    public async Task<IReadOnlyList<GetWarrantiesByAssetResponse>> GetWarrantiesByAssetAsync(
        GetWarrantiesByAssetQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        return await _context.AssetWarranties
            .Where(w => w.AssetId == query.AssetId)
            .OrderByDescending(w => w.StartsOn)
            .Select(w => new GetWarrantiesByAssetResponse(
                w.WarrantyId, w.SupplierId, w.WarrantyNumber, w.StartsOn, w.EndsOn, w.Coverage, w.Version))
            .ToListAsync(cancellationToken);
    
    }

}
