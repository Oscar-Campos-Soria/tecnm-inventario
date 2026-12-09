using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Persistence;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Modules.Installations;

namespace TecnmInventario.Api.Modules.Installations;

public sealed class InstallationsService
{
    private readonly TecnmInventarioDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditLogService _auditLog;
    private readonly IValidationRunner _validation;
    private readonly ITransactionRunner _transactions;

    public InstallationsService(
        TecnmInventarioDbContext context,
        ICurrentUserService currentUser,
        IAuditLogService auditLog,
        IValidationRunner validation,
        ITransactionRunner transactions)
    {
        _context = context;
        _currentUser = currentUser;
        _auditLog = auditLog;
        _validation = validation;
        _transactions = transactions;
    }

    
    public async Task<IReadOnlyList<GetAssetSoftwareResponse>> GetAssetSoftwareAsync(
        GetAssetSoftwareQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        if (!await _context.Assets.AnyAsync(a => a.AssetId == query.AssetId && !a.IsDeleted, cancellationToken))
        {
            throw new KeyNotFoundException("El activo solicitado no existe.");
        }

        var installs = _context.AssetSoftwares.AsNoTracking()
            .Where(i => i.AssetId == query.AssetId && !i.IsDeleted);

        if (!query.IncludeHistory)
        {
            installs = installs.Where(i => i.IsCurrent);
        }

        // Lista por equipo: unas decenas de filas como mucho, sin paginar.
        return await installs
            .OrderByDescending(i => i.IsCurrent).ThenBy(i => i.Software.Name).ThenByDescending(i => i.InstalledAt)
            .Select(i => new GetAssetSoftwareResponse(
                i.AssetSoftwareId,
                i.SoftwareId,
                i.Software.Name,
                i.Software.Vendor,
                i.VersionInstalled,
                i.InstalledAt,
                i.IsCurrent,
                _context.SoftwareLicenseAssignments.Any(a =>
                    a.AssetId == i.AssetId && a.EndedAt == null && a.License.SoftwareId == i.SoftwareId
                    && !a.License.IsDeleted),
                i.Version))
            .ToListAsync(cancellationToken);
    
    }

    
    public async Task<InstallSoftwareResponse> InstallSoftwareAsync(
        InstallSoftwareCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        return await _transactions.RunAsync<InstallSoftwareResponse>(async () =>
        {
            // Lock del activo: ni dos filas vigentes del mismo programa (sin índice único) ni una baja concurrente.
            await AssetRowLock.LockForCheckAsync(_context, command.AssetId, cancellationToken);

            var asset = await _context.Assets
                .Include(a => a.AssetStatus)
                .FirstOrDefaultAsync(a => a.AssetId == command.AssetId && !a.IsDeleted, cancellationToken)
                ?? throw new KeyNotFoundException("El activo solicitado no existe.");

            if (asset.AssetStatus.Code == AssetStatusCodes.DadoDeBaja)
            {
                throw new BusinessRuleViolationException("No se puede instalar software en un activo dado de baja.");
            }

            var version = string.IsNullOrWhiteSpace(command.VersionInstalled) ? null : command.VersionInstalled.Trim();

            // Instalar otra versión del mismo programa la reemplaza: la anterior queda como historial.
            var previous = await _context.AssetSoftwares.FirstOrDefaultAsync(
                i => i.AssetId == asset.AssetId && i.SoftwareId == command.SoftwareId && i.IsCurrent && !i.IsDeleted,
                cancellationToken);

            if (previous is not null && previous.VersionInstalled == version)
            {
                throw new BusinessRuleViolationException("El programa ya está instalado en esa versión en este equipo.");
            }

            if (previous is not null)
            {
                var before = InstallationRules.Snapshot(previous);
                previous.IsCurrent = false;
                previous.UpdatedBy = _currentUser.UserId;

                // UpdatedAt y Version los actualiza el trigger touch_version.
                await _context.SaveChangesAsync(cancellationToken);
                await _context.Entry(previous).ReloadAsync(cancellationToken);

                await _auditLog.LogAsync(
                    tableName: "asset_software",
                    recordId: previous.AssetSoftwareId,
                    action: "UPDATE",
                    oldData: before,
                    newData: InstallationRules.Snapshot(previous),
                    cancellationToken);
            }

            var now = DateTime.UtcNow;
            var install = new AssetSoftware
            {
                AssetId = asset.AssetId,
                SoftwareId = command.SoftwareId,
                VersionInstalled = version,
                InstalledAt = command.InstalledAt?.ToUniversalTime() ?? now,
                IsCurrent = true,
                CreatedAt = now,
                UpdatedAt = now,
                CreatedBy = _currentUser.UserId,
                Version = 1
            };

            _context.AssetSoftwares.Add(install);
            await _context.SaveChangesAsync(cancellationToken);

            await _auditLog.LogAsync(
                tableName: "asset_software",
                recordId: install.AssetSoftwareId,
                action: "INSERT",
                oldData: null,
                newData: InstallationRules.Snapshot(install),
                cancellationToken);

            return new InstallSoftwareResponse(
                install.AssetSoftwareId, install.AssetId, install.SoftwareId, install.VersionInstalled,
                previous?.AssetSoftwareId, install.Version);
    
        }, cancellationToken);
    }

    
    public async Task<UninstallSoftwareResponse> UninstallSoftwareAsync(
        UninstallSoftwareCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        return await _transactions.RunAsync<UninstallSoftwareResponse>(async () =>
        {
            var install = await _context.AssetSoftwares.FirstOrDefaultAsync(
                    i => i.AssetSoftwareId == command.AssetSoftwareId && i.AssetId == command.AssetId && !i.IsDeleted,
                    cancellationToken)
                ?? throw new KeyNotFoundException("La instalación solicitada no existe en este equipo.");

            if (install.Version != command.ExpectedVersion)
            {
                throw new DbUpdateConcurrencyException("La instalación fue modificada por otro usuario mientras tanto.");
            }

            if (!install.IsCurrent)
            {
                throw new BusinessRuleViolationException("El programa ya no está instalado en este equipo.");
            }

            var before = InstallationRules.Snapshot(install);

            _context.Entry(install).Property(i => i.Version).OriginalValue = command.ExpectedVersion;
            install.IsCurrent = false;
            install.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync(cancellationToken);
            await _context.Entry(install).ReloadAsync(cancellationToken);

            await _auditLog.LogAsync(
                tableName: "asset_software",
                recordId: install.AssetSoftwareId,
                action: "UPDATE",
                oldData: before,
                newData: InstallationRules.Snapshot(install),
                cancellationToken);

            // No se libera la licencia en automático: puede reinstalarse; se avisa para que la UI lo ofrezca.
            var hasActiveLicense = await _context.SoftwareLicenseAssignments.AnyAsync(
                a => a.AssetId == install.AssetId && a.EndedAt == null && a.License.SoftwareId == install.SoftwareId,
                cancellationToken);

            return new UninstallSoftwareResponse(install.AssetSoftwareId, hasActiveLicense, install.Version);
    
        }, cancellationToken);
    }

}
