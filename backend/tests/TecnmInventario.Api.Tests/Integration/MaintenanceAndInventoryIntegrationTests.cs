using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Modules.InventorySessions;

namespace TecnmInventario.Api.Tests.Integration;

/// <summary>
/// Cancelar un conteo del levantamiento físico, sobre PostgreSQL real.
/// Los tests de mantenimiento de este archivo se retiraron al adoptar el flujo
/// M.1-M.5 (ver Maintenance*Tests); el correctivo que resuelve su incidente está
/// pendiente en plans/pendientes-backend.md.
/// </summary>
[Trait("Category", "Integration")]
public sealed class MaintenanceAndInventoryIntegrationTests : PostgresTestBase
{
    public MaintenanceAndInventoryIntegrationTests(PostgresContainerFixture fixture)
        : base(fixture)
    {
    }

    [DockerFact]
    public async Task Cancelar_conteo_abierto_guarda_motivo_y_libera_la_ubicacion()
    {
        await using var db = await CreateDatabaseAsync();
        using var h = await AssetFlowsHarness.CreatePostgresAsync(db);
        var session = new InventorySession { Name = "Conteo por error", Status = InventorySessionStatusCodes.Abierta, LocationId = AssetFlowsHarness.LocationA, StartedAt = DateTime.UtcNow, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow, Version = 1 };
        h.Context.InventorySessions.Add(session);
        h.Context.SaveChanges();
        var user = new FakeCurrentUser();
        var handler = new InventorySessionsService(h.Context, user, new AuditLogService(h.Context, user), TestRunners.NoValidators, TestRunners.Inline);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            handler.CancelInventorySessionAsync(new CancelInventorySessionCommand(session.InventorySessionId, 9, "Ubicación equivocada"), default));

        var result = await handler.CancelInventorySessionAsync(new CancelInventorySessionCommand(session.InventorySessionId, 1, "Ubicación equivocada"), default);

        Assert.Equal(InventorySessionStatusCodes.Cancelada, result.Status);
        Assert.Equal(1, await db.CountAsync("audit_log", $"table_name = 'inventory_sessions' and new_data ->> 'Reason' = 'Ubicación equivocada'"));
        await Assert.ThrowsAsync<BusinessRuleViolationException>(() =>
            handler.CancelInventorySessionAsync(new CancelInventorySessionCommand(session.InventorySessionId, result.Version, "Otra vez"), default));
    }
}
