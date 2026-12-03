using Mediator;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Authorization;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Persistence;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Features.Assets.Shared;
using TecnmInventario.Api.Features.Maintenance.Shared;

namespace TecnmInventario.Api.Features.Maintenance.CompleteMaintenance;

public sealed class CompleteMaintenanceHandler
    : ICommandHandler<CompleteMaintenanceCommand, CompleteMaintenanceResponse>
{
    private readonly TecnmInventarioDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditLogService _auditLog;
    private readonly IAssetStatusChanger _assetStatusChanger;
    private readonly IRolePermissionService _permissions;

    // Resolver el incidente es una acción de incidentes: maintenance.manage (que se
    // puede delegar por separado) no basta.
    private const string ResolveIncidentPermission = "incidents.resolve";

    public CompleteMaintenanceHandler(
        TecnmInventarioDbContext context,
        ICurrentUserService currentUser,
        IAuditLogService auditLog,
        IAssetStatusChanger assetStatusChanger,
        IRolePermissionService permissions)
    {
        _context = context;
        _currentUser = currentUser;
        _auditLog = auditLog;
        _assetStatusChanger = assetStatusChanger;
        _permissions = permissions;
    }

    public async ValueTask<CompleteMaintenanceResponse> Handle(
        CompleteMaintenanceCommand command, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();

        // Antes de leer o mutar nada: con resolveIncident hace falta incidents.resolve
        // efectivo (rol o delegación vigente). 403 genérico (regla 21).
        if (command.ResolveIncident
            && !await _permissions.UserHasPermissionAsync(
                userId, _currentUser.RoleCode ?? string.Empty, ResolveIncidentPermission, cancellationToken))
        {
            throw new ForbiddenAccessException(
                $"Usuario {userId} sin {ResolveIncidentPermission} intentó resolver el incidente al completar el mantenimiento {command.MaintenanceRecordId}.");
        }

        // Solo se lee el id del activo, SIN lock (AsNoTracking).
        var assetId = await MaintenanceGuards.ReadAssetIdAsync(
            _context, command.MaintenanceRecordId, cancellationToken);

        // Transacción explícita: cierre + liberación del activo + auditoría, atómicos.
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        // ORDEN DE LOCKS: 1) el activo, SIEMPRE primero  2) el registro (al actualizarlo).
        var lockedAsset = await AssetRowLock.LockAsync(_context, assetId, cancellationToken);
        var asset = await MaintenanceGuards.LoadAssetAsync(_context, assetId, cancellationToken);
        var record = await MaintenanceGuards.LoadRecordAsync(_context, command.MaintenanceRecordId, cancellationToken);

        MaintenanceGuards.EnsureAssetNotDeleted(asset, "completar");
        MaintenanceGuards.EnsureVersion(record, command.ExpectedVersion);

        if (!MaintenanceStatusTransitions.IsAllowed(record.Status, MaintenanceStatusCodes.Completado))
        {
            throw new BusinessRuleViolationException(
                $"Solo se puede completar un mantenimiento en curso (estado actual: {record.Status}).");
        }

        // Antes de tocar el registro: así su UPDATE sigue siendo uno solo (una versión).
        // Resuelto aquí, el incidente ya no cuenta como abierto en la liberación de abajo.
        var resolvedIncidentId = command.ResolveIncident
            ? await ResolveLinkedIncidentAsync(record, command.IncidentSolution!.Trim(), userId, cancellationToken)
            : (long?)null;

        var previousStatus = record.Status;
        record.Status = MaintenanceStatusCodes.Completado;
        record.PerformedAt = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(command.Description))
        {
            record.Description = command.Description.Trim();
        }

        if (!string.IsNullOrWhiteSpace(command.PartsUsed))
        {
            record.PartsUsed = command.PartsUsed.Trim();
        }

        if (command.Cost is { } cost)
        {
            record.Cost = cost;
        }

        if (command.NextMaintenanceAt is { } next)
        {
            record.NextMaintenanceAt = MaintenanceDates.ToUtc(next);
        }

        record.UpdatedBy = userId;

        var release = await MaintenanceAssetRelease.ReleaseAsync(
            _context, _assetStatusChanger, asset, lockedAsset.AssetStatusCode, record,
            $"Mantenimiento #{record.MaintenanceRecordId} completado", cancellationToken);

        await _auditLog.LogAsync(
            tableName: "maintenance_records",
            recordId: record.MaintenanceRecordId,
            action: "UPDATE",
            oldData: new { Status = previousStatus },
            newData: new
            {
                Status = MaintenanceStatusCodes.Completado,
                record.PerformedAt,
                record.Cost,
                record.NextMaintenanceAt,
                record.PartsUsed,
                record.Description,
                AssetStatusAfter = release.AssetStatusCode,
                release.Released,
                release.OpenIncidents,
                ResolvedIncidentId = resolvedIncidentId
            },
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return new CompleteMaintenanceResponse(
            record.MaintenanceRecordId,
            MaintenanceStatusCodes.Completado,
            asset.AssetId,
            release.AssetStatusCode,
            release.Released,
            release.OpenIncidents,
            record.PerformedAt!.Value,
            record.Version,
            resolvedIncidentId);
    }

    /// <summary>
    /// Resuelve el incidente del correctivo con el activo YA bloqueado (regla 19). Si otra
    /// transacción lo resolvió antes, el lock la serializa y aquí se ve cerrado: 400.
    /// </summary>
    private async Task<long> ResolveLinkedIncidentAsync(
        Core.Entities.MaintenanceRecord record, string solution, long userId, CancellationToken cancellationToken)
    {
        var typeCode = await _context.MaintenanceTypes
            .Where(t => t.MaintenanceTypeId == record.MaintenanceTypeId)
            .Select(t => t.Code)
            .FirstAsync(cancellationToken);
        if (typeCode != MaintenanceTypeCodes.Correctivo || record.IncidentId is null)
        {
            throw new BusinessRuleViolationException(
                "Solo un mantenimiento correctivo ligado a un incidente puede resolverlo.");
        }

        var incident = await _context.Incidents
            .Include(i => i.IncidentStatus)
            .FirstOrDefaultAsync(
                i => i.IncidentId == record.IncidentId && i.AssetId == record.AssetId && !i.IsDeleted,
                cancellationToken)
            ?? throw new BusinessRuleViolationException("El incidente ligado al mantenimiento no existe.");

        var previousStatus = incident.IncidentStatus.Code;
        if (!IncidentStatusCodes.Open.Contains(previousStatus))
        {
            throw new BusinessRuleViolationException(
                $"El incidente #{incident.IncidentId} ya no está abierto; no se puede resolver con este mantenimiento.");
        }

        incident.IncidentStatusId = await _context.IncidentStatuses
            .Where(s => s.Code == IncidentStatusCodes.Resuelto && !s.IsDeleted)
            .Select(s => s.IncidentStatusId)
            .FirstAsync(cancellationToken);
        incident.Solution = solution;
        incident.ResolvedAt = DateTime.UtcNow;
        incident.UpdatedBy = userId;

        await _context.SaveChangesAsync(cancellationToken);
        await _context.Entry(incident).ReloadAsync(cancellationToken);

        await _auditLog.LogAsync(
            tableName: "incidents",
            recordId: incident.IncidentId,
            action: "UPDATE",
            oldData: new { Status = previousStatus },
            newData: new
            {
                Status = IncidentStatusCodes.Resuelto,
                incident.Solution,
                incident.ResolvedAt,
                ResolvedByMaintenanceId = record.MaintenanceRecordId
            },
            cancellationToken);

        return incident.IncidentId;
    }
}
