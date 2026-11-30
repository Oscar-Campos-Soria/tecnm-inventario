using Mediator;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Persistence;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Features.Maintenance.Shared;

namespace TecnmInventario.Api.Features.Maintenance.RecordMaintenance;

/// <summary>
/// Registra un mantenimiento ya realizado (COMPLETADO). Regla 19: transacción
/// propia, el activo es el primer lock, se recarga y solo entonces se decide.
/// No cambia el estado del activo (status_before/after quedan null: dato
/// desconocido) ni el del incidente, que solo se vincula. Al nacer COMPLETADO
/// no interfiere con el índice de un solo EN_CURSO por activo.
/// </summary>
public sealed class RecordMaintenanceHandler : ICommandHandler<RecordMaintenanceCommand, RecordMaintenanceResponse>
{
    private readonly TecnmInventarioDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditLogService _auditLog;

    public RecordMaintenanceHandler(
        TecnmInventarioDbContext context, ICurrentUserService currentUser, IAuditLogService auditLog)
    {
        _context = context;
        _currentUser = currentUser;
        _auditLog = auditLog;
    }

    public async ValueTask<RecordMaintenanceResponse> Handle(
        RecordMaintenanceCommand command, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var performedAt = MaintenanceDates.ToUtc(command.PerformedAt!.Value);
        var startedAt = command.StartedAt is { } started ? MaintenanceDates.ToUtc(started) : performedAt;

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        // 1) El activo es SIEMPRE el primer lock; decisiones con la fila fresca.
        var lockedAsset = await AssetRowLock.LockAsync(_context, command.AssetId, cancellationToken);
        var asset = await MaintenanceGuards.LoadAssetAsync(_context, command.AssetId, cancellationToken);

        MaintenanceGuards.EnsureAssetNotDeleted(asset, "registrar");
        if (lockedAsset.AssetStatusCode == AssetStatusCodes.DadoDeBaja)
        {
            throw new BusinessRuleViolationException(
                "No se puede registrar un mantenimiento sobre un activo dado de baja.");
        }

        // 2) Incidente opcional: del mismo activo, en cualquier estado (solo se vincula).
        if (command.IncidentId is { } incidentId)
        {
            var incidentAssetId = await _context.Incidents
                .Where(i => i.IncidentId == incidentId)
                .Select(i => (long?)i.AssetId)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new BusinessRuleViolationException("El incidente especificado no existe.");

            if (incidentAssetId != command.AssetId)
            {
                throw new BusinessRuleViolationException("El incidente indicado no pertenece a este activo.");
            }
        }

        var record = new MaintenanceRecord
        {
            AssetId = command.AssetId,
            MaintenanceTypeId = command.MaintenanceTypeId,
            // SIEMPRE explícito: no se depende del DEFAULT 'PROGRAMADO' de la columna.
            Status = MaintenanceStatusCodes.Completado,
            StartedAt = startedAt,
            PerformedAt = performedAt,
            NextMaintenanceAt = command.NextMaintenanceAt is { } next ? MaintenanceDates.ToUtc(next) : null,
            PerformedBy = command.PerformedBy ?? userId,
            Description = command.Description!.Trim(),
            PartsUsed = string.IsNullOrWhiteSpace(command.PartsUsed) ? null : command.PartsUsed.Trim(),
            Cost = command.Cost,
            IncidentId = command.IncidentId,
            CreatedBy = userId
        };
        _context.MaintenanceRecords.Add(record);

        await _context.SaveChangesAsync(cancellationToken);
        await _context.Entry(record).ReloadAsync(cancellationToken);

        // Proyección explícita (regla 16): sin secretos.
        await _auditLog.LogAsync(
            tableName: "maintenance_records",
            recordId: record.MaintenanceRecordId,
            action: "INSERT",
            oldData: null,
            newData: new
            {
                record.MaintenanceRecordId,
                record.AssetId,
                record.MaintenanceTypeId,
                Status = MaintenanceStatusCodes.Completado,
                record.StartedAt,
                record.PerformedAt,
                record.NextMaintenanceAt,
                record.PerformedBy,
                record.Description,
                record.PartsUsed,
                record.Cost,
                record.IncidentId,
                Retroactive = true,
                AssetStatus = lockedAsset.AssetStatusCode
            },
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return new RecordMaintenanceResponse(
            record.MaintenanceRecordId, record.Status, record.AssetId, record.PerformedAt!.Value, record.Version);
    }
}
