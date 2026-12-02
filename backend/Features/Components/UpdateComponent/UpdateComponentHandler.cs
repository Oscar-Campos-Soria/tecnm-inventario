using Mediator;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Features.Components.Shared;

namespace TecnmInventario.Api.Features.Components.UpdateComponent;

public sealed class UpdateComponentHandler : ICommandHandler<UpdateComponentCommand, ComponentWriteResponse>
{
    private readonly TecnmInventarioDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditLogService _auditLog;

    public UpdateComponentHandler(
        TecnmInventarioDbContext context, ICurrentUserService currentUser, IAuditLogService auditLog)
    {
        _context = context;
        _currentUser = currentUser;
        _auditLog = auditLog;
    }

    public async ValueTask<ComponentWriteResponse> Handle(
        UpdateComponentCommand command, CancellationToken cancellationToken)
    {
        await ComponentRules.EnsureAssetInServiceAsync(_context, command.AssetId, cancellationToken);
        var component = await ComponentRules.LoadAsync(
            _context, command.AssetId, command.AssetComponentId, command.ExpectedVersion, cancellationToken);

        // Un retirado es historial: se corrige con otro reemplazo, no editándolo.
        if (component.RemovedAt is not null)
        {
            throw new BusinessRuleViolationException("Un componente retirado no se puede editar.");
        }

        var description = ComponentRules.NullIfBlank(command.Description);
        var serial = ComponentRules.NullIfBlank(command.SerialNumber);
        var installedAt = command.InstalledAt.ToUniversalTime();

        // Regla 15: sin cambios reales no hay UPDATE ni auditoría.
        if (component.Description == description && component.SerialNumber == serial && component.InstalledAt == installedAt)
        {
            return new ComponentWriteResponse(component.AssetComponentId, component.Version);
        }

        var before = ComponentRules.Snapshot(component);
        _context.Entry(component).Property(c => c.Version).OriginalValue = command.ExpectedVersion;
        component.Description = description;
        component.SerialNumber = serial;
        component.InstalledAt = installedAt;
        component.UpdatedBy = _currentUser.UserId;

        await _context.SaveChangesAsync(cancellationToken);
        await _context.Entry(component).ReloadAsync(cancellationToken);

        await _auditLog.LogAsync(
            tableName: "asset_components",
            recordId: component.AssetComponentId,
            action: "UPDATE",
            oldData: before,
            newData: ComponentRules.Snapshot(component),
            cancellationToken);

        return new ComponentWriteResponse(component.AssetComponentId, component.Version);
    }
}
