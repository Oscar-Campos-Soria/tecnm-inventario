using Mediator;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Persistence;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Features.Assets.Shared;
using TecnmInventario.Api.Features.Maintenance.Shared;

namespace TecnmInventario.Api.Features.Disposals.CreateDisposal;

/// <summary>
/// Baja formal: única vía para llevar un activo a DADO_DE_BAJA (el cambio
/// manual de estado ya no la acepta). El activo permanece en assets.
/// </summary>
public sealed class CreateDisposalHandler : ICommandHandler<CreateDisposalCommand, CreateDisposalResponse>
{
    private readonly TecnmInventarioDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditLogService _auditLog;
    private readonly IAssetStatusChanger _assetStatusChanger;

    public CreateDisposalHandler(
        TecnmInventarioDbContext context,
        ICurrentUserService currentUser,
        IAuditLogService auditLog,
        IAssetStatusChanger assetStatusChanger)
    {
        _context = context;
        _currentUser = currentUser;
        _auditLog = auditLog;
        _assetStatusChanger = assetStatusChanger;
    }

    public async ValueTask<CreateDisposalResponse> Handle(
        CreateDisposalCommand command, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();

        var asset = await _context.Assets
            .Include(a => a.AssetStatus)
            .FirstOrDefaultAsync(a => a.AssetId == command.AssetId && !a.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("El activo solicitado no existe.");

        // Regla 19: la baja decide según otras filas (incidentes, asignaciones,
        // mantenimientos). Transacción propia, el activo es SIEMPRE el primer lock,
        // se recarga y se compara la versión fresca; solo entonces se valida y muta.
        // Acta + cancelación de programados + estado del activo + audit_log: todo o nada.
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        var lockedAsset = await AssetRowLock.LockAsync(_context, asset.AssetId, cancellationToken);
        await _context.Entry(asset).ReloadAsync(cancellationToken);

        if (asset.IsDeleted)
        {
            throw new BusinessRuleViolationException(
                $"No se puede dar de baja el activo #{asset.AssetId}: está eliminado lógicamente.");
        }

        // Concurrencia optimista contra la versión fresca, tras el lock (409).
        if (asset.Version != command.ExpectedVersion)
            throw new DbUpdateConcurrencyException("El activo fue modificado por otra persona.");

        if (lockedAsset.AssetStatusCode == AssetStatusCodes.DadoDeBaja
            || await _context.AssetDisposals.AnyAsync(d => d.AssetId == asset.AssetId, cancellationToken))
        {
            throw new BusinessRuleViolationException("El activo ya fue dado de baja.");
        }

        var openCodes = IncidentStatusCodes.Open.ToArray();
        var openIncidents = await _context.Incidents.CountAsync(
            i => i.AssetId == asset.AssetId && openCodes.Contains(i.IncidentStatus.Code), cancellationToken);
        if (openIncidents > 0)
        {
            throw new BusinessRuleViolationException(
                $"El activo tiene {openIncidents} incidente(s) abierto(s); resuélvalos antes de darlo de baja.");
        }

        if (await _context.AssetAssignments.AnyAsync(a => a.AssetId == asset.AssetId && a.ReturnedAt == null, cancellationToken))
        {
            throw new BusinessRuleViolationException(
                "El activo tiene una asignación activa; regístrese la devolución antes de darlo de baja.");
        }

        // M.3 (I4): la baja exige que no haya mantenimiento EN_CURSO.
        if (await _context.MaintenanceRecords.AnyAsync(
                m => m.AssetId == asset.AssetId && m.Status == MaintenanceStatusCodes.EnCurso && !m.IsDeleted,
                cancellationToken))
        {
            throw new BusinessRuleViolationException(
                "El activo tiene un mantenimiento en curso. Ciérralo o cancélalo antes de darlo de baja.");
        }

        var reasonCode = await _context.DisposalReasons
            .Where(r => r.DisposalReasonId == command.DisposalReasonId && !r.IsDeleted)
            .Select(r => r.Code)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new BusinessRuleViolationException("El motivo de baja especificado no existe.");

        var folio = command.Folio.Trim();
        if (await _context.AssetDisposals.AnyAsync(d => d.Folio == folio, cancellationToken))
            throw new BusinessRuleViolationException($"Ya existe una baja con el folio {folio}.");

        // M.3 (I4): los PROGRAMADOS se cancelan en esta misma transacción, antes de la baja.
        await CancelScheduledMaintenanceAsync(asset.AssetId, userId, cancellationToken);

        var disposal = new AssetDisposal
        {
            AssetId = asset.AssetId,
            DisposalReasonId = command.DisposalReasonId,
            Folio = folio,
            Dictamen = string.IsNullOrWhiteSpace(command.Dictamen) ? null : command.Dictamen.Trim(),
            DisposedAt = command.DisposedAt ?? DateOnly.FromDateTime(DateTime.UtcNow),
            CreatedBy = userId,
            UpdatedBy = userId,
            Version = 1
        };
        _context.AssetDisposals.Add(disposal);

        // ChangeAsync guarda todo lo pendiente (la baja incluida) junto con el estado.
        var change = await _assetStatusChanger.ChangeAsync(
            asset, AssetStatusCodes.DadoDeBaja, $"Baja formal, folio {folio}", cancellationToken);

        await _auditLog.LogAsync(
            tableName: "asset_disposals",
            recordId: disposal.AssetDisposalId,
            action: "INSERT",
            oldData: null,
            newData: new
            {
                disposal.AssetDisposalId,
                disposal.AssetId,
                Reason = reasonCode,
                disposal.Folio,
                disposal.DisposedAt,
                disposal.Dictamen
            },
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return new CreateDisposalResponse(
            disposal.AssetDisposalId, asset.AssetId, disposal.Folio, disposal.DisposedAt,
            change.NewStatusCode, change.NewVersion);
    }

    /// <summary>
    /// Cancela todos los mantenimientos PROGRAMADOS del activo (con el activo ya
    /// bloqueado: el activo es siempre el primer lock) y audita cada uno.
    /// Movido desde UpdateAssetStatus (M.3), que ya no acepta DADO_DE_BAJA.
    /// </summary>
    private async Task CancelScheduledMaintenanceAsync(long assetId, long userId, CancellationToken cancellationToken)
    {
        var scheduled = await _context.MaintenanceRecords
            .Where(m => m.AssetId == assetId && m.Status == MaintenanceStatusCodes.Programado && !m.IsDeleted)
            .OrderBy(m => m.MaintenanceRecordId)
            .ToListAsync(cancellationToken);

        if (scheduled.Count == 0)
        {
            return;
        }

        foreach (var record in scheduled)
        {
            record.Status = MaintenanceStatusCodes.Cancelado;
            record.CancelledAt = DateTime.UtcNow;
            record.CancellationReason = "Cancelado por baja del activo.";
            record.UpdatedBy = userId;
        }

        await _context.SaveChangesAsync(cancellationToken);

        foreach (var record in scheduled)
        {
            await _auditLog.LogAsync(
                tableName: "maintenance_records",
                recordId: record.MaintenanceRecordId,
                action: "UPDATE",
                oldData: new { Status = MaintenanceStatusCodes.Programado },
                newData: new
                {
                    Status = MaintenanceStatusCodes.Cancelado,
                    record.CancelledAt,
                    record.CancellationReason
                },
                cancellationToken);
        }
    }
}
