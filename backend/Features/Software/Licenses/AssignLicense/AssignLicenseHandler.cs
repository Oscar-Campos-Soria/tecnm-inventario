using Mediator;
using TecnmInventario.Api.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Features.Software.Licenses.Shared;

namespace TecnmInventario.Api.Features.Software.Licenses.AssignLicense;

public sealed class AssignLicenseHandler : ICommandHandler<AssignLicenseCommand, AssignLicenseResponse>
{
    private readonly TecnmInventarioDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditLogService _auditLog;

    public AssignLicenseHandler(
        TecnmInventarioDbContext context, ICurrentUserService currentUser, IAuditLogService auditLog)
    {
        _context = context;
        _currentUser = currentUser;
        _auditLog = auditLog;
    }

    public async ValueTask<AssignLicenseResponse> Handle(
        AssignLicenseCommand command, CancellationToken cancellationToken)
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
    }
}
