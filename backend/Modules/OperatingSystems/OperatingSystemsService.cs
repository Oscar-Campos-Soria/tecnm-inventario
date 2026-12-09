using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Persistence;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Modules.OperatingSystems;

public sealed class OperatingSystemsService
{
    private readonly TecnmInventarioDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditLogService _auditLog;
    private readonly IValidationRunner _validation;
    private readonly ITransactionRunner _transactions;

    public OperatingSystemsService(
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

    private static object Snapshot(AssetOsHistory o)
        => new { o.AssetId, o.OsName, o.OsVersion, o.InstalledAt, o.IsCurrent, o.Version };

    
    public async Task<IReadOnlyList<GetAssetOsResponse>> GetAssetOsAsync(
        GetAssetOsQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        if (!await _context.Assets.AnyAsync(a => a.AssetId == query.AssetId, cancellationToken))
            throw new KeyNotFoundException("El activo solicitado no existe.");

        return await _context.AssetOsHistories
            .AsNoTracking()
            .Where(o => o.AssetId == query.AssetId && (query.IncludeHistory || o.IsCurrent))
            .OrderByDescending(o => o.IsCurrent).ThenByDescending(o => o.InstalledAt).ThenByDescending(o => o.AssetOsHistoryId)
            .Select(o => new GetAssetOsResponse(o.AssetOsHistoryId, o.OsName, o.OsVersion, o.InstalledAt, o.IsCurrent, o.Version))
            .ToListAsync(cancellationToken);
    
    }

    
    public async Task<RegisterAssetOsResponse> RegisterAssetOsAsync(
        RegisterAssetOsCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        return await _transactions.RunAsync<RegisterAssetOsResponse>(async () =>
        {
            // Lock del activo: ni una baja concurrente ni dos SO vigentes a la vez (el índice único parcial respalda).
            await AssetRowLock.LockForCheckAsync(_context, command.AssetId, cancellationToken);

            var status = await _context.Assets
                .Where(a => a.AssetId == command.AssetId && !a.IsDeleted)
                .Select(a => a.AssetStatus.Code)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("El activo solicitado no existe.");
            if (status == AssetStatusCodes.DadoDeBaja)
                throw new BusinessRuleViolationException("No se puede registrar el sistema operativo de un activo dado de baja.");

            var name = command.OsName.Trim();
            var version = string.IsNullOrWhiteSpace(command.OsVersion) ? null : command.OsVersion.Trim();
            var installedAt = command.InstalledAt?.ToUniversalTime() ?? DateTime.UtcNow;

            var previous = await _context.AssetOsHistories
                .FirstOrDefaultAsync(o => o.AssetId == command.AssetId && o.IsCurrent, cancellationToken);

            if (previous is not null)
            {
                if (string.Equals(previous.OsName, name, StringComparison.OrdinalIgnoreCase) && previous.OsVersion == version)
                    throw new BusinessRuleViolationException("Ese sistema operativo ya es el vigente en este equipo.");
                if (installedAt < previous.InstalledAt)
                    throw new BusinessRuleViolationException("La fecha no puede ser anterior a la del sistema operativo vigente.");

                var before = Snapshot(previous);
                previous.IsCurrent = false;
                previous.UpdatedBy = _currentUser.UserId;
                // UpdatedAt y Version los actualiza el trigger touch_version.
                await _context.SaveChangesAsync(cancellationToken);
                await _context.Entry(previous).ReloadAsync(cancellationToken);

                await _auditLog.LogAsync(
                    "asset_os_history", previous.AssetOsHistoryId, "UPDATE", before, Snapshot(previous), cancellationToken);
            }

            var now = DateTime.UtcNow;
            var os = new AssetOsHistory
            {
                AssetId = command.AssetId,
                OsName = name,
                OsVersion = version,
                InstalledAt = installedAt,
                IsCurrent = true,
                CreatedAt = now,
                UpdatedAt = now,
                CreatedBy = _currentUser.UserId,
                Version = 1
            };
            _context.AssetOsHistories.Add(os);
            await _context.SaveChangesAsync(cancellationToken);

            await _auditLog.LogAsync("asset_os_history", os.AssetOsHistoryId, "INSERT", null, Snapshot(os), cancellationToken);

            return new RegisterAssetOsResponse(os.AssetOsHistoryId, previous?.AssetOsHistoryId, os.Version);
    
        }, cancellationToken);
    }

}
